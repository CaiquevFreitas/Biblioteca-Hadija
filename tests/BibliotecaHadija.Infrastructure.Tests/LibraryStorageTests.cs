using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BibliotecaHadija.Infrastructure.Tests;

public sealed class LibraryStorageTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("HadijaTests-");
    private LibraryPaths Paths => new(_root.FullName);

    private ServiceProvider CreateServices() =>
        new ServiceCollection().AddLibrary(_root.FullName).BuildServiceProvider(validateScopes: true);

    private static Task InitializeAsync(ServiceProvider services) =>
        services.GetRequiredService<LibraryStorage>().InitializeAsync();

    private static LibraryDbContext Context(ServiceProvider services) =>
        services.GetRequiredService<IDbContextFactory<LibraryDbContext>>().CreateDbContext();

    [Fact]
    public async Task BooksSurviveRestartAndNamesAreNotUnique()
    {
        BookDetails original;
        long duplicateId;
        using (var first = CreateServices())
        {
            await InitializeAsync(first);
            using var db = Context(first);
            Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.True(Directory.Exists(Paths.Covers));
            Assert.True(Directory.Exists(Paths.Logs));
            var books = first.GetRequiredService<BookService>();
            await books.CreateAsync("Zebra");
            original = await books.CreateAsync(" Árvore ");
            duplicateId = (await books.CreateAsync("Árvore")).Id;
            Assert.True(original.Id > 0 && duplicateId > original.Id);
        }

        using (var second = CreateServices())
        {
            await InitializeAsync(second);
            var books = second.GetRequiredService<BookService>();
            Assert.Equal(original, await books.GetAsync(original.Id));
            Assert.Equal(DateTimeKind.Utc, (await books.GetAsync(original.Id)).CreatedAt.Kind);
            Assert.Equal(new[] { original.Id, duplicateId, 1L }, (await books.ListAsync()).Select(b => b.Id));
            await Assert.ThrowsAsync<InvalidTitleException>(() => books.CreateAsync("  "));
            await Assert.ThrowsAsync<InvalidTitleException>(() => books.UpdateAsync(original.Id, ""));
            Assert.Equal(original, await books.GetAsync(original.Id));
            var changed = await books.UpdateAsync(original.Id, "  Íris  ");
            Assert.Equal(original.CreatedAt, changed.CreatedAt);
            Assert.Equal("Íris", changed.Title);
            await books.DeleteAsync(duplicateId, false);
            Assert.Equal(3, (await books.ListAsync()).Count);
            await books.DeleteAsync(duplicateId, true);
        }

        using var third = CreateServices();
        await InitializeAsync(third);
        var reloaded = third.GetRequiredService<BookService>();
        Assert.Equal("Íris", (await reloaded.GetAsync(original.Id)).Title);
        await Assert.ThrowsAsync<BookNotFoundException>(() => reloaded.GetAsync(duplicateId));
        Assert.Equal(2, (await reloaded.ListAsync()).Count);
        using var connection = Open(Paths.Database);
        Assert.Equal("IRIS", Scalar(connection, "SELECT NormalizedTitle FROM Books WHERE Id = 2"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(Paths.Maintenance));
    }

    [Fact]
    public async Task OnlyOneSessionCanWrite()
    {
        using var first = CreateServices();
        await InitializeAsync(first);
        using var second = CreateServices();
        await Assert.ThrowsAsync<LibraryStartupException>(() => InitializeAsync(second));
    }

    [Fact]
    public async Task DatabaseEnforcesConstraintsAndCascadesOnlyDependentRows()
    {
        using var services = CreateServices();
        await InitializeAsync(services);
        var books = services.GetRequiredService<BookService>();
        await books.CreateAsync("Um");
        using var db = Context(services);
        db.Database.OpenConnection();
        var connection = (SqliteConnection)db.Database.GetDbConnection();
        Assert.Equal(1L, Scalar(connection, "PRAGMA foreign_keys"));
        foreach (var invalid in new[] {
            "UPDATE Books SET Title=' '", "UPDATE Books SET Status=3", "UPDATE Books SET PageCount=0",
            "UPDATE Books SET CurrentPage=-1", "UPDATE Books SET PageCount=2, CurrentPage=3",
            "UPDATE Books SET IsFavorite=2", "UPDATE Books SET VolumeNumber=1", "UPDATE Books SET SeriesId=2",
            "INSERT INTO BookAuthors VALUES (1,1)" })
            AssertConstraint(connection, invalid);

        Execute(connection, """
            INSERT INTO Authors VALUES (1,'A','A');
            INSERT INTO Series VALUES (1,'S','S',NULL);
            UPDATE Books SET SeriesId=1, VolumeNumber=1;
            INSERT INTO BookAuthors VALUES (1,1);
            INSERT INTO BookGenres SELECT 1, Id FROM Genres WHERE Name='Drama';
            INSERT INTO BookCovers VALUES (1,1,'um.png',1,'2026-01-01T00:00:00Z');
            INSERT INTO RatingCriteria VALUES (1,'C','C',1);
            INSERT INTO BookRatings VALUES (1,1,1,NULL,'2026-01-01T00:00:00Z','2026-01-01T00:00:00Z');
            INSERT INTO CriterionScores VALUES (1,1,0,0);
            """);
        AssertConstraint(connection, "INSERT INTO BookAuthors VALUES (1,1)");
        AssertConstraint(connection, "INSERT INTO Authors VALUES (2,'a','A')");
        AssertConstraint(connection, "DELETE FROM Series");
        AssertConstraint(connection, "DELETE FROM RatingCriteria");
        AssertConstraint(connection, "INSERT INTO BookCovers VALUES (2,1,'dois.png',1,'2026-01-01T00:00:00Z')");
        AssertConstraint(connection, "UPDATE BookRatings SET Mode=0");
        AssertConstraint(connection, "UPDATE CriterionScores SET ScoreTenths=101");
        AssertConstraint(connection, "UPDATE CriterionScores SET IsNotApplicable=1");
        await books.DeleteAsync(1, true);
        foreach (var table in new[] { "Books", "BookAuthors", "BookGenres", "BookCovers", "BookRatings", "CriterionScores" })
            Assert.Equal(0L, Scalar(connection, $"SELECT COUNT(*) FROM {table}"));
        Assert.Equal(1L, Scalar(connection, "SELECT COUNT(*) FROM Genres WHERE Name='Drama'"));
        foreach (var table in new[] { "Authors", "Series", "RatingCriteria" })
            Assert.Equal(1L, Scalar(connection, $"SELECT COUNT(*) FROM {table}"));
        Assert.Null(Scalar(connection, "PRAGMA foreign_key_check"));
    }

    [Fact]
    public async Task ExistingDatabaseIsCopiedBeforeMigrationAndNotAgainOnRestart()
    {
        Directory.CreateDirectory(Paths.Data);
        using (var old = Open(Paths.Database))
            Execute(old, "CREATE TABLE Legacy (Title TEXT); INSERT INTO Legacy VALUES ('Anterior')");
        using (var services = CreateServices())
        {
            await InitializeAsync(services);
            using var db = Context(services);
            Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
        }

        using var reopened = CreateServices();
        await InitializeAsync(reopened);
        var directory = Assert.Single(Directory.GetDirectories(Paths.Maintenance));
        using var copy = Open(Path.Combine(directory, "biblioteca.db"), SqliteOpenMode.ReadOnly);
        Assert.Equal("ok", Scalar(copy, "PRAGMA integrity_check"));
        Assert.Equal("Anterior", Scalar(copy, "SELECT Title FROM Legacy"));
        Assert.Null(Scalar(copy, "SELECT name FROM sqlite_master WHERE name='Books'"));
    }

    [Theory]
    [InlineData("missing.png")]
    [InlineData("../outside.png")]
    public async Task MissingOrUnsafeCoverAbortsBeforeMigration(string path)
    {
        Directory.CreateDirectory(Paths.Data);
        File.WriteAllText(Path.Combine(_root.FullName, "outside.png"), "externo");
        using var old = Open(Paths.Database);
        Execute(old, "CREATE TABLE BookCovers (RelativePath TEXT)");
        using var insert = old.CreateCommand();
        insert.CommandText = "INSERT INTO BookCovers VALUES ($path)";
        insert.Parameters.AddWithValue("$path", path);
        insert.ExecuteNonQuery();

        using var services = CreateServices();
        var error = await Assert.ThrowsAsync<LibraryStartupException>(() => InitializeAsync(services));
        Assert.Contains("não foi iniciada", error.Message);
        Assert.Null(Scalar(old, "SELECT name FROM sqlite_master WHERE name='__EFMigrationsHistory'"));
        Assert.Equal(path, Scalar(old, "SELECT RelativePath FROM BookCovers"));
    }

    [Fact]
    public async Task MigrationFailurePreservesVerifiedSnapshotWithWalAndOnlyReferencedCovers()
    {
        Directory.CreateDirectory(Paths.Data);
        Directory.CreateDirectory(Paths.Covers);
        File.WriteAllText(Path.Combine(Paths.Covers, "a.png"), "conteúdo de teste");
        File.WriteAllText(Path.Combine(Paths.Covers, "b.png"), "sem vínculo");
        using var old = Open(Paths.Database);
        // O conflito de nome força uma falha real na criação das tabelas.
        Execute(old, """
            PRAGMA journal_mode=WAL;
            PRAGMA wal_autocheckpoint=0;
            CREATE TABLE BookCovers (RelativePath TEXT);
            INSERT INTO BookCovers VALUES ('a.png');
            """);
        using var services = CreateServices();
        var error = await Assert.ThrowsAsync<LibraryStartupException>(() => InitializeAsync(services));
        var directory = Assert.Single(Directory.GetDirectories(Paths.Maintenance));
        Assert.Contains(Path.GetFileName(directory), error.Message);
        using var copy = Open(Path.Combine(directory, "biblioteca.db"), SqliteOpenMode.ReadOnly);
        Assert.Equal("ok", Scalar(copy, "PRAGMA integrity_check"));
        Assert.Null(Scalar(copy, "PRAGMA foreign_key_check"));
        Assert.Equal("a.png", Scalar(copy, "SELECT RelativePath FROM BookCovers"));
        Assert.Equal("a.png", Scalar(old, "SELECT RelativePath FROM BookCovers"));
        Assert.Equal("conteúdo de teste", File.ReadAllText(Path.Combine(directory, "covers", "a.png")));
        Assert.False(File.Exists(Path.Combine(directory, "covers", "b.png")));
    }

    [Fact]
    public async Task UnknownMigrationBlocksEditingWithoutChangingHistory()
    {
        using (var first = CreateServices())
            await InitializeAsync(first);

        using var connection = Open(Paths.Database);
        Execute(connection, "INSERT INTO __EFMigrationsHistory VALUES ('20990101000000_Future', '10.0.16')");
        var count = Scalar(connection, "SELECT COUNT(*) FROM __EFMigrationsHistory");
        using var services = CreateServices();
        var error = await Assert.ThrowsAsync<LibraryStartupException>(() => InitializeAsync(services));
        Assert.Contains("versão", error.Message);
        Assert.Equal(count, Scalar(connection, "SELECT COUNT(*) FROM __EFMigrationsHistory"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(Paths.Maintenance));
    }

    [Fact]
    public async Task DamagedDatabaseIsNeverReplaced()
    {
        Directory.CreateDirectory(Paths.Data);
        File.WriteAllText(Paths.Database, "inválido");
        using var services = CreateServices();
        await Assert.ThrowsAsync<SqliteException>(() => InitializeAsync(services));
        Assert.Equal("inválido", File.ReadAllText(Paths.Database));
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode = SqliteOpenMode.ReadWriteCreate)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false
        }.ToString());
        connection.Open();
        return connection;
    }

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void AssertConstraint(SqliteConnection connection, string sql) =>
        Assert.Equal(19, Assert.Throws<SqliteException>(() => Execute(connection, sql)).SqliteErrorCode);

    public void Dispose() => _root.Delete(recursive: true);
}
