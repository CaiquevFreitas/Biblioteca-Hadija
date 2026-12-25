using BibliotecaHadija.Application.Statistics;

namespace BibliotecaHadija.Presentation.ViewModels;

public sealed record Indicator(string Label, string Value);
public sealed record StatusCount(string Label, int Count, int Total);

public sealed class SummaryViewModel(LibrarySummary summary)
{
    public LibrarySummary Data => summary;
    public Indicator[] Indicators { get; } =
    [
        new("Total de livros", summary.Total.ToString()),
        new("Favoritos", summary.Favorites.ToString()),
        new("Nota média", RatingEditorViewModel.Format(summary.Average) is { Length: > 0 } value ? value : "—"),
        new("Não iniciados", summary.NotStarted.ToString()),
        new("Lendo", summary.Reading.ToString()),
        new("Lidos", summary.Read.ToString())
    ];
    public StatusCount[] Statuses { get; } =
    [
        new("Não iniciados", summary.NotStarted, summary.Total),
        new("Lendo", summary.Reading, summary.Total),
        new("Lidos", summary.Read, summary.Total)
    ];
    public HistoryEntry[] Dated { get; } = summary.History.Where(h => h.FinishedAt.HasValue).ToArray();
    public HistoryEntry[] Undated { get; } = summary.History.Where(h => !h.FinishedAt.HasValue).ToArray();
    public string RatingInfo => summary.Rated == 0 ? "Ainda não há livros avaliados." :
        $"Livros avaliados: {summary.Rated} de {summary.Total}. A média considera apenas os livros avaliados.";
}
