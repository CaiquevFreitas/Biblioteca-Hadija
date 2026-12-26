using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Application.Ratings;
using BibliotecaHadija.Application.Statistics;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;
using BibliotecaHadija.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BibliotecaHadija.Infrastructure.Tests;

public sealed class RatingTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("HadijaRatings-");

    private async Task<ServiceProvider> OpenAsync()
    {
        var services = new ServiceCollection().AddLibrary(_root.FullName).BuildServiceProvider();
        await services.GetRequiredService<LibraryStorage>().InitializeAsync();
        return services;
    }

    [Fact]
    public async Task TextsAndCriteriaSurviveRestartAndDeactivation()
    {
        var input = new BookInput("Mar", [], [], null, null, [], null, Synopsis: "Um mar", Review: "A\r\nB");
        long id;
        using (var first = await OpenAsync())
        {
            var catalog = first.GetRequiredService<CatalogService>();
            foreach (var name in new[] { "Enredo", "Escrita", "Personagens", "Final" })
                await catalog.SaveAsync(CatalogKind.Criterion, null, name);
            await Assert.ThrowsAsync<ValidationException>(() => catalog.SaveAsync(CatalogKind.Criterion, null, " ENRÊDO "));
            var books = first.GetRequiredService<BookService>();
            id = await books.SaveAsync(null, input);
            await first.GetRequiredService<RatingService>().SaveAsync(id,
                RatingValue.ByCriteria([new(1, 8), new(2, 6), new(3, null)]));
            await catalog.SetCriterionActiveAsync(1, false, false);
            Assert.True((await catalog.ListAsync()).Single(c => c.Kind == CatalogKind.Criterion && c.Id == 1).IsActive);
            await catalog.SetCriterionActiveAsync(1, false, true);
            await catalog.SaveAsync(CatalogKind.Criterion, 1, "Trama");
            await books.ToggleFavoriteAsync(id);
        }

        using var session = await OpenAsync();
        var service = session.GetRequiredService<BookService>();
        var ratings = session.GetRequiredService<RatingService>();
        var criteria = session.GetRequiredService<CatalogService>();
        var saved = await service.GetAsync(id);
        Assert.Equal(input.Synopsis, saved.Synopsis);
        Assert.Equal(input.Review, saved.Review);
        Assert.Equal(7m, saved.Rating!.FinalScore);
        Assert.Equal(3, saved.Rating.Marks.Count);
        Assert.Contains(new CriterionMark(3, null), saved.Rating.Marks);
        var inactive = (await criteria.ListAsync()).Single(c => c.Name == "Trama");
        Assert.False(inactive.IsActive);
        Assert.Equal(1, inactive.BookCount);
        await Assert.ThrowsAsync<ValidationException>(() => criteria.DeleteAsync(inactive, true));
        var other = await service.CreateAsync("Rio");
        await Assert.ThrowsAsync<ValidationException>(() => ratings.SaveAsync(other.Id, saved.Rating));
        await Assert.ThrowsAsync<ValidationException>(() => ratings.SaveAsync(id, RatingValue.ByCriteria([new(42, 1)])));
        await Assert.ThrowsAsync<ValidationException>(() => ratings.SaveAsync(id, RatingValue.Direct(0)));
        await ratings.SaveAsync(id, RatingValue.ByCriteria([new(1, 8), new(3, 9), new(4, null)]));
        Assert.Equal(8.5m, (await service.GetAsync(id)).Rating!.FinalScore);
        await criteria.SetCriterionActiveAsync(1, true, false);
        await ratings.SaveAsync(other.Id, saved.Rating);
        await ratings.SaveAsync(id, RatingValue.Direct(0), true);
        await service.SaveAsync(id, input with { Synopsis = "", Review = "Nova" });
        var edited = await service.GetAsync(id);
        Assert.Null(edited.Synopsis);
        Assert.Equal("Nova", edited.Review);
        Assert.Equal(0, edited.Rating!.FinalScore);
        await service.DeleteAsync(other.Id, true);
        await using var db = session.GetRequiredService<IDbContextFactory<LibraryDbContext>>().CreateDbContext();
        Assert.Empty(await db.Set<CriterionScore>().ToArrayAsync());
        Assert.Single(await db.Set<BookRating>().ToArrayAsync());
        Assert.Equal(4, await db.Set<RatingCriterion>().CountAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task HistoryAndOverviewFollowCurrentStatusAndAverageOnlyRatedBooks()
    {
        using var session = await OpenAsync();
        var books = session.GetRequiredService<BookService>();
        var ratings = session.GetRequiredService<RatingService>();
        var stats = session.GetRequiredService<IStatisticsQuery>();
        var empty = await stats.GetAsync();
        Assert.Null(empty.Average);
        Assert.Equal(0, empty.Total);
        Assert.Empty(empty.History);
        var start = new DateOnly(2020, 1, 1);
        var input = new BookInput("A", [], [], null, null, [], null, new(ReadingStatus.Read, StartedAt: start));
        var undated = await books.SaveAsync(null, input);
        var older = await books.SaveAsync(null, input with { Reading = input.Reading! with { FinishedAt = start } });
        var current = await books.SaveAsync(null, input with { Reading = new(ReadingStatus.Reading) });
        await books.CreateAsync("B");
        await books.ToggleFavoriteAsync(undated);
        await ratings.SaveAsync(older, RatingValue.Direct(0));
        var first = await stats.GetAsync();
        Assert.Equal((4, 1, 1, 2, 1, 1), (first.Total, first.NotStarted, first.Reading, first.Read, first.Favorites, first.Rated));
        Assert.Equal(0m, first.Average);
        Assert.Equal([older, undated], first.History.Select(h => h.Id));
        await books.SaveAsync(current, input with { Reading = input.Reading! with { FinishedAt = start.AddDays(1) } });
        await session.GetRequiredService<CatalogService>().SaveAsync(CatalogKind.Criterion, null, "Trama");
        await ratings.SaveAsync(current, RatingValue.ByCriteria([new(1, 8.1m)]));
        var updated = await stats.GetAsync();
        Assert.Equal([current, older, undated], updated.History.Select(h => h.Id));
        Assert.Equal(start, updated.History[0].StartedAt);
        Assert.Null(updated.History[^1].FinishedAt);
        Assert.Equal(3, updated.Read);
        Assert.Equal(4.1m, updated.Average);
        await books.SaveAsync(current, input with { Reading = new(ReadingStatus.Reading), ReadingLossConfirmed = true });
        await ratings.RemoveAsync(older, true);
        await ratings.RemoveAsync(current, true);
        var final = await stats.GetAsync();
        Assert.Null(final.Average);
        Assert.Equal([older, undated], final.History.Select(h => h.Id));
    }

    [Fact]
    public async Task HistoryOnlyIncludesVolumeWhenAssigned()
    {
        using var session = await OpenAsync();
        var books = session.GetRequiredService<BookService>();
        var catalog = session.GetRequiredService<CatalogService>();
        await catalog.SaveAsync(CatalogKind.Series, null, "Trilogia");
        var series = (await catalog.ListAsync()).Single(i => i.Kind == CatalogKind.Series);
        var input = new BookInput("Sol", [], [], series.Id, 3, [], null, new(ReadingStatus.Read));
        var numbered = await books.SaveAsync(null, input);
        var unnumbered = await books.SaveAsync(null, input with { VolumeNumber = null });
        var standalone = await books.SaveAsync(null, input with { SeriesId = null, VolumeNumber = null });

        var summary = await session.GetRequiredService<IStatisticsQuery>().GetAsync();
        var volumes = summary.History.ToDictionary(entry => entry.Id, entry => entry.VolumeNumber);
        Assert.Equal(3, volumes[numbered]);
        Assert.Null(volumes[unnumbered]);
        Assert.Null(volumes[standalone]);
    }

    [Fact]
    public async Task FailureDuringModeChangePreservesDirectScore()
    {
        using var session = await OpenAsync();
        var service = session.GetRequiredService<BookService>();
        var ratings = session.GetRequiredService<RatingService>();
        await Assert.ThrowsAsync<BookNotFoundException>(() => ratings.SaveAsync(99, RatingValue.Direct(1)));
        var book = await service.CreateAsync("Sol");
        await ratings.SaveAsync(book.Id, RatingValue.Direct(10));
        await session.GetRequiredService<CatalogService>().SaveAsync(CatalogKind.Criterion, null, "Trama");
        await using var db = session.GetRequiredService<IDbContextFactory<LibraryDbContext>>().CreateDbContext();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectScore BEFORE INSERT ON CriterionScores BEGIN SELECT RAISE(ABORT, 'test'); END;
            """);
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            ratings.SaveAsync(book.Id, RatingValue.ByCriteria([new(1, 5)]), true));
        Assert.Equal(10, (await service.GetAsync(book.Id)).Rating!.FinalScore);
    }

    public void Dispose() => _root.Delete(true);
}
