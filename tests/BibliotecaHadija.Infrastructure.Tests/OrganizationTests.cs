using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BibliotecaHadija.Infrastructure.Tests;

public sealed class OrganizationTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("HadijaCatalog-");
    private LibraryPaths Paths => new(_root.FullName);

    private async Task<ServiceProvider> OpenAsync()
    {
        var services = new ServiceCollection().AddLibrary(_root.FullName).BuildServiceProvider();
        await services.GetRequiredService<LibraryStorage>().InitializeAsync();
        return services;
    }

    [Fact]
    public async Task LabelsAreUniqueWithinKindAndRelationshipsSurviveRestart()
    {
        long id;
        using (var services = await OpenAsync())
        {
            var catalog = services.GetRequiredService<CatalogService>();
            foreach (var kind in Enum.GetValues<CatalogKind>())
            {
                await catalog.SaveAsync(kind, null, "  Âmbar ");
                await Assert.ThrowsAsync<ValidationException>(() => catalog.SaveAsync(kind, null, "ambar"));
                await catalog.SaveAsync(kind, null, "B");
                await Assert.ThrowsAsync<ValidationException>(() => catalog.SaveAsync(kind, 2, "AMBAR"));
                await catalog.SaveAsync(kind, 2, "Brisa", kind == CatalogKind.Series ? "  Trilogia " : null);
            }

            var books = services.GetRequiredService<BookService>();
            var input = new BookInput("Luz", [1, 2], [1, 2], 2, 3, [], null);
            id = await books.SaveAsync(null, input);
            await Assert.ThrowsAsync<ValidationException>(() => books.SaveAsync(id, input with { Title = "Outra", GenreIds = [99] }));
            await Assert.ThrowsAsync<ValidationException>(() => books.SaveAsync(id, input with { SeriesId = 99 }));
            await books.SaveAsync(null, input);
        }

        using var reopened = await OpenAsync();
        var library = reopened.GetRequiredService<BookService>();
        var book = await library.GetAsync(id);
        Assert.Equal("Luz", book.Title);
        Assert.Equal(["Âmbar", "Brisa"], book.Authors.Select(a => a.Name));
        Assert.Equal(book.Authors, book.Genres);
        Assert.Equal("Brisa", book.Series?.Name);
        Assert.Equal(3, book.VolumeNumber);

        var labels = reopened.GetRequiredService<CatalogService>();
        var entries = await labels.ListAsync();
        Assert.Equal("Trilogia", entries.Single(i => i.Kind == CatalogKind.Series && i.Id == 2).Description);
        foreach (var entry in entries.Where(i => i.Id == 2))
        {
            Assert.Equal(2, entry.BookCount);
            await labels.DeleteAsync(entry, false);
            Assert.Contains(entry, await labels.ListAsync());
            await labels.DeleteAsync(entry, true);
        }

        var remaining = await library.ListAsync();
        Assert.Equal(2, remaining.Count);
        Assert.All(remaining, b =>
        {
            Assert.Null(b.Series);
            Assert.Null(b.VolumeNumber);
            Assert.Equal("Âmbar", Assert.Single(b.Authors).Name);
            Assert.Equal("Âmbar", Assert.Single(b.Genres).Name);
        });

        await library.SaveAsync(id, new("Revisado", [], [], 1, null, [], null));
        Assert.Empty((await library.GetAsync(id)).Authors);
        await library.DeleteAsync(id, true);
        Assert.Equal("Âmbar", Assert.Single(Assert.Single(await library.ListAsync()).Genres).Name);
    }

    // O teste de persistência substitui o codec WPF. O fluxo visual usa o decodificador do Windows.
    private sealed class TestDecoder : IImageDecoder
    {
        public void Verify(Stream stream, bool png)
        {
            if (!png) throw new ValidationException(CoverImage.Invalid);
        }
    }

    private string Source => Path.Combine(_root.FullName, "original.jpg");
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";

    private async Task<CoverChoice> ImportAsync(ServiceProvider services)
    {
        await File.WriteAllBytesAsync(Source, Convert.FromBase64String(Png));
        var covers = new CoverService(services.GetRequiredService<ICoverFiles>(), new TestDecoder());
        return new(null, await covers.ImportAsync(Source));
    }

    [Fact]
    public async Task CoversCanBeSwitchedAndRemovedWithoutTouchingSource()
    {
        long id;
        using (var first = await OpenAsync())
        {
            var books = first.GetRequiredService<BookService>();
            var cover = await ImportAsync(first);
            id = await books.SaveAsync(null, new("Luz", [], [], null, null, [cover, cover], 1));
        }

        using var services = await OpenAsync();
        var library = services.GetRequiredService<BookService>();
        var items = (await library.GetAsync(id)).Covers;
        Assert.Equal(2, items.Count);
        Assert.Single(items, c => c.IsPrimary);
        Assert.All(items, c =>
        {
            Assert.Matches("^[0-9a-f]{32}[.]png$", c.RelativePath);
            Assert.Equal(File.ReadAllBytes(Source), File.ReadAllBytes(Path.Combine(Paths.Covers, c.RelativePath)));
        });

        var changes = new BookInput("Luz", [], [], null, null, items.Select(c => new CoverChoice(c.Id, null)).ToArray(), 1);
        await library.SaveAsync(id, changes);
        Assert.Equal(items[1].Id, (await library.GetAsync(id)).PrimaryCover?.Id);
        await library.SaveAsync(id, changes with { Covers = [changes.Covers[0]], PrimaryIndex = 0 });
        Assert.Equal(items[0].Id, (await library.GetAsync(id)).PrimaryCover?.Id);
        Assert.Single(Directory.GetFiles(Paths.Covers));
        await library.DeleteAsync(id, true);
        Assert.Empty(Directory.GetFiles(Paths.Covers));
        Assert.Equal(Convert.FromBase64String(Png), File.ReadAllBytes(Source));
    }

    [Fact]
    public async Task FailedImportAndSqlRollbackLeavePreviousBookAndCoverIntact()
    {
        using var services = await OpenAsync();
        var books = services.GetRequiredService<BookService>();
        var choice = await ImportAsync(services);
        var input = new BookInput("Luz", [], [], null, null, [choice], 0);
        var id = await books.SaveAsync(null, input);
        var path = Assert.Single(Directory.GetFiles(Paths.Covers));
        var files = services.GetRequiredService<ICoverFiles>();
        var covers = new CoverService(files, new TestDecoder());
        await File.WriteAllBytesAsync(Source, [255, 216, 255, 217]);
        await Assert.ThrowsAsync<ValidationException>(() => covers.ImportAsync(Source));
        await File.WriteAllBytesAsync(Source, [0, 1, 2]);
        await Assert.ThrowsAsync<ValidationException>(() => covers.ImportAsync(Source));
        await Assert.ThrowsAsync<ValidationException>(() => Task.Run(() => files.ReadManagedAsync("../original.jpg", default)));
        using (var file = File.Create(Source))
            file.SetLength(CoverImage.MaxBytes + 1);
        await Assert.ThrowsAsync<ValidationException>(() => covers.ImportAsync(Source));

        await using var db = services.GetRequiredService<IDbContextFactory<LibraryDbContext>>().CreateDbContext();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectCover BEFORE INSERT ON BookCovers BEGIN SELECT RAISE(ABORT, 'test'); END;
            """);
        await Assert.ThrowsAsync<DbUpdateException>(() => books.SaveAsync(id, input with { Title = "Outra" }));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(Paths.Covers)));
        var original = await books.GetAsync(id);
        Assert.Equal("Luz", original.Title);
        Assert.Equal(Path.GetFileName(path), original.PrimaryCover?.RelativePath);
    }

    [Fact]
    public async Task LockedCoverCleanupRetriesOnRestartAndPreservesReferencedImages()
    {
        using (var services = await OpenAsync())
        {
            var books = services.GetRequiredService<BookService>();
            var image = await ImportAsync(services);
            var id = await books.SaveAsync(null, new("Luz", [], [], null, null, [image, image], 0));
            var items = (await books.GetAsync(id)).Covers;
            using var locked = File.OpenRead(Path.Combine(Paths.Covers, items[0].RelativePath));
            await books.SaveAsync(id, new("Luz", [], [], null, null, [new(items[1].Id, null)], 0));
            if (OperatingSystem.IsWindows())
                Assert.Single(Directory.GetFiles(Paths.Maintenance, "*.cleanup"));
            File.WriteAllText(Path.Combine(Paths.Maintenance, items[1].RelativePath + ".cleanup"), "");
        }

        using var restart = await OpenAsync();
        Assert.Single(Directory.GetFiles(Paths.Covers));
        Assert.Empty(Directory.GetFiles(Paths.Maintenance));
    }

    public void Dispose() => _root.Delete(true);
}
