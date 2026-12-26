using BibliotecaHadija.Application.Statistics;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaHadija.Infrastructure.Persistence.Repositories;

internal sealed class StatisticsQuery(IDbContextFactory<LibraryDbContext> factory) : IStatisticsQuery
{
    public Task<LibrarySummary> GetAsync(CancellationToken token = default) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(token);
            var books = db.Books.AsNoTracking();
            var counts = await books.GroupBy(b => b.Status)
                .Select(g => new { Status = g.Key, Count = g.Count(), Favorites = g.Count(b => b.IsFavorite) })
                .ToDictionaryAsync(g => g.Status, token);
            var history = await books.Where(b => b.Status == ReadingStatus.Read)
                .OrderByDescending(b => b.FinishedAt).ThenBy(b => b.Id)
                .Select(b => new HistoryEntry(b.Id, b.Title, b.StartedAt, b.FinishedAt, b.VolumeNumber)).ToListAsync(token);
            var ratings = await db.Set<BookRating>().AsNoTracking().Include(r => r.Scores).ToListAsync(token);
            var average = ratings.Average(r => (decimal?)r.ToValue().FinalScore);
            return new LibrarySummary(counts.GetValueOrDefault(ReadingStatus.NotStarted)?.Count ?? 0,
                counts.GetValueOrDefault(ReadingStatus.Reading)?.Count ?? 0, history.Count,
                counts.Values.Sum(c => c.Favorites), ratings.Count,
                average.HasValue ? Math.Round(average.Value, 1, MidpointRounding.AwayFromZero) : null, history);
        }, token);
}
