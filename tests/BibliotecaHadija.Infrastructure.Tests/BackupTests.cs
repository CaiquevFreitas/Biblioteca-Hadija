using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using BibliotecaHadija.Application.Backup;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Ratings;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BibliotecaHadija.Infrastructure.Tests;

public sealed class BackupTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("HadijaBackup-");
    private LibraryPaths Paths => new(Path.Combine(_root.FullName, "library"));
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    private sealed class Decoder : IImageDecoder
    {
        public void Verify(Stream stream, bool png)
        {
            if (!png || stream.Length != Png.Length) throw new ValidationException(CoverImage.Invalid);
        }
    }

    private async Task<ServiceProvider> OpenAsync()
    {
        var provider = new ServiceCollection().AddLibrary(Paths.Root).AddSingleton<IImageDecoder, Decoder>().BuildServiceProvider();
        await provider.GetRequiredService<LibraryStorage>().InitializeAsync();
        return provider;
    }

    private static async Task<long> AddAsync(BookService books)
    {
        var image = CoverImage.Decode(Png, new Decoder());
        return await books.SaveAsync(null, new("Acervo", [], [], null, null, [new(null, image), new(null, image)], 1));
    }

    private async Task<string> ExportAsync(BackupService backups) =>
        Path.Combine(_root.FullName, await backups.CreateAsync(_root.FullName));

    [Fact]
    public async Task ExportAndRestoreAreExclusiveAndRecoverBooksImagesAndRatingsAcrossRestart()
    {
        long id;
        using (var services = await OpenAsync())
        {
            var books = services.GetRequiredService<BookService>();
            var backups = services.GetRequiredService<BackupService>();
            id = await AddAsync(books);
            await services.GetRequiredService<RatingService>().SaveAsync(id, RatingValue.Direct(0));
            File.WriteAllText(Path.Combine(Paths.Covers, "unused.png"), "sem vínculo");
            var archive = await ExportAsync(backups);
            using (var zip = ZipFile.OpenRead(archive))
            {
                Assert.Equal(4, zip.Entries.Count);
                Assert.NotNull(zip.GetEntry("manifest.json"));
                Assert.Null(zip.GetEntry("covers/unused.png"));
            }
            await books.DeleteAsync(id, true);
            await books.CreateAsync("Anterior");
            Assert.False(await backups.RestoreAsync(archive, _ => false));
            Assert.Equal("Anterior", Assert.Single(await books.ListAsync()).Title);
            Assert.Empty(Directory.GetDirectories(Paths.Maintenance));

            using (var db = services.GetRequiredService<IDbContextFactory<LibraryDbContext>>().CreateDbContext())
                await Assert.ThrowsAsync<ValidationException>(() => ExportAsync(backups));

            await using (var prepared = await services.GetRequiredService<IBackupStore>().PrepareAsync(archive))
            {
                await Assert.ThrowsAsync<ValidationException>(() => books.CreateAsync("Concorrente"));
                await Assert.ThrowsAsync<ValidationException>(() => ExportAsync(backups));
            }

            Assert.True(await backups.RestoreAsync(archive, created => created.Offset == TimeSpan.Zero));
            Assert.Equal("Acervo", Assert.Single(await books.ListAsync()).Title);
            var previous = Assert.Single(Directory.GetDirectories(Paths.Maintenance, "previous-*"));
            using var copy = new SqliteConnection($"Data Source={new LibraryPaths(previous).Database};Mode=ReadOnly;Pooling=False");
            copy.Open();
            using var query = copy.CreateCommand();
            query.CommandText = "SELECT Title FROM Books";
            Assert.Equal("Anterior", query.ExecuteScalar());
        }

        using var reopened = await OpenAsync();
        var book = await reopened.GetRequiredService<BookService>().GetAsync(id);
        Assert.Equal(0m, book.Rating!.FinalScore);
        Assert.Single(book.Covers, c => c.IsPrimary);
        Assert.Equal(2, book.Covers.Count);
        foreach (var cover in book.Covers)
            Assert.Equal(Png, File.ReadAllBytes(Path.Combine(Paths.Covers, cover.RelativePath)));
    }

    [Theory]
    [InlineData("traversal")]
    [InlineData("duplicate")]
    [InlineData("hash")]
    [InlineData("format")]
    [InlineData("migration")]
    [InlineData("missing")]
    [InlineData("image")]
    [InlineData("foreign-key")]
    [InlineData("schema")]
    [InlineData("history")]
    [InlineData("primary")]
    [InlineData("garbage")]
    public async Task InvalidArchiveIsRejectedBeforeConfirmation(string fault)
    {
        using var services = await OpenAsync();
        var books = services.GetRequiredService<BookService>();
        var backups = services.GetRequiredService<BackupService>();
        await AddAsync(books);
        var archive = await ExportAsync(backups);
        await books.CreateAsync("Preservado");
        if (fault == "garbage") File.WriteAllText(archive, "inválido");
        else Tamper(archive, fault);

        var asked = false;
        await Assert.ThrowsAsync<ValidationException>(() => backups.RestoreAsync(archive, _ => asked = true));
        Assert.False(asked);
        Assert.Equal(2, (await books.ListAsync()).Count);
        Assert.Equal(2, Directory.GetFiles(Paths.Covers).Length);
        Assert.Empty(Directory.GetDirectories(Paths.Maintenance));
    }

    private void Tamper(string archive, string fault)
    {
        using var zip = ZipFile.Open(archive, ZipArchiveMode.Update);
        var entry = zip.GetEntry("manifest.json")!;
        JsonNode manifest;
        using (var reader = entry.Open()) manifest = JsonNode.Parse(reader)!;
        var files = manifest["files"]!;
        var cover = zip.Entries.First(e => e.FullName.StartsWith("covers/", StringComparison.Ordinal));
        const string database = "data/biblioteca.db";
        switch (fault)
        {
            case "traversal": using (var stream = zip.CreateEntry("../outside").Open()) stream.WriteByte(1); break;
            case "duplicate": using (var stream = zip.CreateEntry(database).Open()) stream.WriteByte(1); break;
            case "hash": files[database] = "00"; break;
            case "format": manifest["formatVersion"] = 2; break;
            case "migration": manifest["migration"] = "Future"; break;
            case "missing":
                files.AsObject().Remove(cover.FullName);
                cover.Delete();
                break;
            case "image":
                Replace(cover, [0, 1, 2]);
                break;
            default:
                var path = Path.Combine(_root.FullName, "changed.db");
                var db = zip.GetEntry(database)!;
                db.ExtractToFile(path);
                using (var connection = new SqliteConnection($"Data Source={path};Pooling=False;Foreign Keys=False"))
                {
                    connection.Open();
                    using var command = connection.CreateCommand();
                    command.CommandText = fault switch
                    {
                        "foreign-key" => "INSERT INTO BookAuthors VALUES (1, 999)",
                        "schema" => "DROP TABLE BookGenres",
                        "history" => "DELETE FROM __EFMigrationsHistory",
                        "primary" => "UPDATE BookCovers SET IsPrimary=0",
                        _ => throw new InvalidOperationException()
                    };
                    command.ExecuteNonQuery();
                }
                Replace(db, File.ReadAllBytes(path));
                break;
        }
        using var writer = entry.Open();
        writer.SetLength(0);
        writer.Write(System.Text.Encoding.UTF8.GetBytes(manifest.ToJsonString()));

        void Replace(ZipArchiveEntry item, byte[] bytes)
        {
            files[item.FullName] = Convert.ToHexString(SHA256.HashData(bytes));
            using var stream = item.Open();
            stream.SetLength(0);
            stream.Write(bytes);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task StartupRollsBackAnInterruptedSwapBeforeCreatingAnyDatabase(int step)
    {
        using (var services = await OpenAsync())
            await AddAsync(services.GetRequiredService<BookService>());

        var saved = new LibraryPaths(Path.Combine(Paths.Maintenance, "restore.pending"));
        Directory.CreateDirectory(saved.Root);
        Directory.Move(Paths.Data, saved.Data);
        if (step >= 2) Directory.Move(Paths.Covers, saved.Covers);
        if (step >= 3)
        {
            Directory.CreateDirectory(Paths.Data);
            File.WriteAllText(Paths.Database, "troca incompleta");
        }
        if (step >= 4) Directory.CreateDirectory(Paths.Covers);

        using var reopened = await OpenAsync();
        Assert.True(reopened.GetRequiredService<LibraryStorage>().Recovered);
        Assert.Equal("Acervo", Assert.Single(await reopened.GetRequiredService<BookService>().ListAsync()).Title);
        Assert.Equal(2, Directory.GetFiles(Paths.Covers).Length);
        Assert.False(Directory.Exists(saved.Root));
    }

    [Fact]
    public async Task FailedVerificationAfterSwapRollsBackBothFoldersAndAllowsRetry()
    {
        using var services = await OpenAsync();
        var books = services.GetRequiredService<BookService>();
        var backups = services.GetRequiredService<BackupService>();
        var id = await AddAsync(books);
        var archive = await ExportAsync(backups);
        await books.UpdateAsync(id, "Antes da troca");
        var originals = Directory.GetFiles(Paths.Covers);

        await Assert.ThrowsAsync<ValidationException>(() => backups.RestoreAsync(archive, _ =>
        {
            var work = Assert.Single(Directory.GetDirectories(Paths.Maintenance, "backup-*.partial"));
            var stage = new LibraryPaths(Path.Combine(work, "stage"));
            File.WriteAllText(Directory.GetFiles(stage.Covers).First(), "falha simulada");
            return true;
        }));

        Assert.Equal("Antes da troca", (await books.GetAsync(id)).Title);
        Assert.All(originals, path => Assert.Equal(Png, File.ReadAllBytes(path)));
        Assert.False(Directory.Exists(Path.Combine(Paths.Maintenance, "restore.pending")));
        Assert.True(await backups.RestoreAsync(archive, _ => true));
        Assert.Equal("Acervo", (await books.GetAsync(id)).Title);
    }

    [Fact]
    public async Task IncompleteRecoveryNeverStartsANewDatabase()
    {
        var pending = new LibraryPaths(Path.Combine(Paths.Maintenance, "restore.pending"));
        Directory.CreateDirectory(pending.Covers);
        using var provider = new ServiceCollection().AddLibrary(Paths.Root).BuildServiceProvider();
        await Assert.ThrowsAsync<LibraryStartupException>(() =>
            provider.GetRequiredService<LibraryStorage>().InitializeAsync());
        Assert.False(File.Exists(Paths.Database));
        Assert.True(Directory.Exists(pending.Root));
    }

    [Fact]
    public async Task MissingSourceCoverPreventsExportAndReplacement()
    {
        using var services = await OpenAsync();
        var books = services.GetRequiredService<BookService>();
        var backups = services.GetRequiredService<BackupService>();
        var archive = await ExportAsync(backups);
        await AddAsync(books);
        File.Move(Directory.GetFiles(Paths.Covers).First(), Path.Combine(_root.FullName, "external.png"));
        await Assert.ThrowsAsync<ValidationException>(() => ExportAsync(backups));
        await Assert.ThrowsAsync<ValidationException>(() => backups.RestoreAsync(archive, _ => true));
        Assert.Single(await books.ListAsync());
        Assert.Single(Directory.GetFiles(_root.FullName, "*.zip"));
        Assert.Empty(Directory.GetDirectories(Paths.Maintenance));
    }

    public void Dispose() => _root.Delete(true);
}
