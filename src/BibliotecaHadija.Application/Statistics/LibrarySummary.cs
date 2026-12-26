namespace BibliotecaHadija.Application.Statistics;

public sealed record HistoryEntry(long Id, string Title, DateOnly? StartedAt, DateOnly? FinishedAt, int? VolumeNumber);

public sealed record LibrarySummary(int NotStarted, int Reading, int Read, int Favorites, int Rated,
    decimal? Average, IReadOnlyList<HistoryEntry> History)
{
    public int Total => NotStarted + Reading + Read;
}

public interface IStatisticsQuery
{
    Task<LibrarySummary> GetAsync(CancellationToken token = default);
}
