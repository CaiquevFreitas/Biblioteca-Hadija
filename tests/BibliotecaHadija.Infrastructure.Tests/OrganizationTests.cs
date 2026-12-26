using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;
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
    public async Task DefaultGenresCanBeEditedAndDeletedPermanently()
    {
        using (var services = await OpenAsync())
        {
            var catalog = services.GetRequiredService<CatalogService>();
            var genres = (await catalog.ListAsync()).Where(i => i.Kind == CatalogKind.Genre).ToArray();
            string[] expected =
            [
                "Autoajuda e Desenvolvimento", "Autobiografia", "Aventura", "Biografia", "Drama", "Fantasia",
                "Ficção", "Ficção Científica", "Horror", "Infantil", "Infantojuvenil", "Mistério", "Policial",
                "Romance", "Suspense", "Técnico, didático ou acadêmico", "Terror", "Tragédia"
            ];
            Assert.Equal(expected.Order(), genres.Select(g => g.Name).Order());
            await Assert.ThrowsAsync<ValidationException>(() => catalog.SaveAsync(CatalogKind.Genre, null, "ficcao cientifica"));
            await catalog.SaveAsync(CatalogKind.Genre, genres.Single(g => g.Name == "Drama").Id, "Teatro");
            await catalog.DeleteAsync(genres.Single(g => g.Name == "Terror"), true);
        }

        using var restart = await OpenAsync();
        var entries = await restart.GetRequiredService<CatalogService>().ListAsync();
        Assert.Contains(entries, i => i.Name == "Teatro");
        Assert.DoesNotContain(entries, i => i.Name is "Drama" or "Terror");
    }

    [Fact]
    public async Task UpgradePreservesExistingGenresAndBookLinks()
    {
        Directory.CreateDirectory(Paths.Data);
        long bookId;
        using (var old = new ServiceCollection().AddLibrary(_root.FullName).BuildServiceProvider())
        {
            using var db = old.GetRequiredService<IDbContextFactory<LibraryDbContext>>().CreateDbContext();
            await db.Database.MigrateAsync("20261223235107_InitialCreate");
            var catalog = old.GetRequiredService<CatalogService>();
            await catalog.SaveAsync(CatalogKind.Genre, null, "Poesia");
            await catalog.SaveAsync(CatalogKind.Genre, null, "FICCAO");
            bookId = await old.GetRequiredService<BookService>().SaveAsync(null, new("Sol", [], [1, 2], null, null, [], null));
        }

        using var upgraded = await OpenAsync();
        var entries = await upgraded.GetRequiredService<CatalogService>().ListAsync();
        Assert.Equal(19, entries.Count(i => i.Kind == CatalogKind.Genre));
        var book = await upgraded.GetRequiredService<BookService>().GetAsync(bookId);
        Assert.Equal([new BookLabel(2, "FICCAO"), new BookLabel(1, "Poesia")], book.Genres);
        Assert.Single(Directory.GetDirectories(Paths.Maintenance));
    }

    [Fact]
    public async Task SearchCombinesAllFiltersAndPreservesReadingAndFavoriteAcrossSessions()
    {
        var date = new DateOnly(2020, 1, 1);
        BookInput input;
        long id;
        using (var first = await OpenAsync())
        {
            var catalog = first.GetRequiredService<CatalogService>();
            foreach (var kind in Enum.GetValues<CatalogKind>())
            {
                await catalog.SaveAsync(kind, null, "Lúcia");
                await catalog.SaveAsync(kind, null, "Íris");
            }
            var genres = (await catalog.ListAsync()).Where(i => i.Kind == CatalogKind.Genre)
                .ToDictionary(i => i.Name, i => i.Id);
            input = new BookInput("Águas", [1, 2], [genres["Lúcia"], genres["Íris"]], 1, 2, [], null,
                new(ReadingStatus.Reading, 300, 120, date));
            var service = first.GetRequiredService<BookService>();
            id = await service.SaveAsync(null, input);
            await service.ToggleFavoriteAsync(id);
            await service.SaveAsync(null, input);
            await service.CreateAsync("Sol");
        }

        using var restart = await OpenAsync();
        var books = restart.GetRequiredService<BookService>();
        var filter = new BookSearch("  iRiS ", ReadingStatus.Reading, 1, input.GenreIds[1], 1, true);
        var match = Assert.Single(await books.SearchAsync(filter));
        Assert.Equal(id, match.Id);
        Assert.True(match.IsFavorite);
        Assert.Equal(input.Reading, match.Reading);
        Assert.Equal(40m, match.Reading.Percentage);
        Assert.Equal(2, (await books.SearchAsync(new("gUAs"))).Count);
        Assert.Equal(2, (await books.SearchAsync(new("lucia"))).Count);
        foreach (var mismatch in new[]
        {
            filter with { Term = "%" }, filter with { Status = ReadingStatus.Read },
            filter with { AuthorId = 3 }, filter with { GenreId = 99 }, filter with { SeriesId = 2 }
        })
            Assert.Empty(await books.SearchAsync(mismatch));

        await books.SaveAsync(id, input with { Reading = new(ReadingStatus.Read, 300, 120, date, date) });
        var read = await books.GetAsync(id);
        Assert.Equal(300, read.Reading.CurrentPage);
        Assert.Equal(date, read.Reading.FinishedAt);
        Assert.True(read.IsFavorite);
        await books.ToggleFavoriteAsync(id);
        Assert.Empty(await books.SearchAsync(new(FavoritesOnly: true)));
        await books.SaveAsync(id, input with { Reading = new(PageCount: 300), ReadingLossConfirmed = true });
        Assert.Equal(new ReadingProgress(PageCount: 300), (await books.GetAsync(id)).Reading);
    }

    [Fact]
    public async Task UnknownTotalSurvivesRenameAndRejectedUpdates()
    {
        using var services = await OpenAsync();
        var books = services.GetRequiredService<BookService>();
        var progress = new ReadingProgress(ReadingStatus.Reading, CurrentPage: 120);
        var input = new BookInput("Luz", [], [], null, null, [], null, progress);
        var id = await books.SaveAsync(null, input);
        await books.UpdateAsync(id, "Luar");
        await Assert.ThrowsAsync<InvalidReadingException>(() =>
            books.SaveAsync(id, input with { Reading = progress with { PageCount = 119 } }));
        await Assert.ThrowsAsync<InvalidReadingException>(() =>
            books.SaveAsync(id, input with { Reading = new() }));
        var saved = await books.GetAsync(id);
        Assert.Equal("Luar", saved.Title);
        Assert.Equal(progress, saved.Reading);
        Assert.Null(saved.Reading.Percentage);
    }

    [Fact]
    public async Task AllSortsBreakTiesByAscendingId()
    {
        using var services = await OpenAsync();
        var books = services.GetRequiredService<BookService>();
        await books.CreateAsync("Água");
        await books.CreateAsync("Zebra");
        await books.CreateAsync("agua");
        await using var db = services.GetRequiredService<IDbContextFactory<LibraryDbContext>>().CreateDbContext();
        await db.Books.ExecuteUpdateAsync(s => s.SetProperty(b => b.CreatedAt, new DateTime(2020, 1, 1)));
        await db.Books.Where(b => b.Id == 3).ExecuteUpdateAsync(s => s.SetProperty(b => b.CreatedAt, new DateTime(2021, 1, 1)));
        Assert.Equal([1L, 3, 2], (await books.ListAsync()).Select(b => b.Id));
        Assert.Equal([2L, 1, 3], (await books.SearchAsync(new(Order: BookOrder.TitleDescending))).Select(b => b.Id));
        Assert.Equal([3L, 1, 2], (await books.SearchAsync(new(Order: BookOrder.Newest))).Select(b => b.Id));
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
                var second = (await catalog.ListAsync()).Single(i => i.Kind == kind && i.Name == "B");
                await Assert.ThrowsAsync<ValidationException>(() => catalog.SaveAsync(kind, second.Id, "AMBAR"));
                await catalog.SaveAsync(kind, second.Id, "Brisa", kind == CatalogKind.Series ? "  Trilogia " : null);
            }

            var books = services.GetRequiredService<BookService>();
            var genreIds = (await catalog.ListAsync()).Where(i => i.Kind == CatalogKind.Genre && i.Name is "Âmbar" or "Brisa")
                .Select(i => i.Id).ToArray();
            var input = new BookInput("Luz", [1, 2], genreIds, 2, 3, [], null);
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
        Assert.Equal(["Âmbar", "Brisa"], book.Genres.Select(g => g.Name));
        Assert.Equal("Brisa", book.Series?.Name);
        Assert.Equal(3, book.VolumeNumber);

        var labels = reopened.GetRequiredService<CatalogService>();
        var entries = await labels.ListAsync();
        Assert.Equal("Trilogia", entries.Single(i => i.Kind == CatalogKind.Series && i.Id == 2).Description);
        foreach (var entry in entries.Where(i => i.Name == "Brisa" && i.Kind != CatalogKind.Criterion))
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
