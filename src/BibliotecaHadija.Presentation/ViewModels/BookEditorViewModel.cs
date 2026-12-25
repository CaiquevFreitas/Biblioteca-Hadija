using System.Collections.ObjectModel;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BibliotecaHadija.Presentation.ViewModels;

public partial class LabelOption(CatalogItem item, bool selected) : ObservableObject
{
    public CatalogItem Item { get; } = item;
    private readonly bool _original = selected;
    public bool Changed => Selected != _original;

    [ObservableProperty]
    private bool _selected = selected;
}

public partial class CoverOption(CoverDetails? original, CoverImage? import) : ObservableObject
{
    public CoverChoice Choice { get; } = new(original?.Id, import);
    public object? Source { get; } = (object?)import ?? original?.RelativePath;

    [ObservableProperty]
    private bool _primary = original?.IsPrimary == true;
}

public partial class BookEditorViewModel : ObservableObject
{
    private readonly IBookDialogs _dialogs;
    private readonly BookDetails? _original;
    public long? Id => _original?.Id;
    public LabelOption[] Authors { get; }
    public LabelOption[] Genres { get; }
    public IReadOnlyList<CatalogItem> Series { get; }
    public ObservableCollection<CoverOption> Covers { get; }
    public ReadingEditorViewModel Reading { get; }

    [ObservableProperty] private string _title;
    [ObservableProperty] private string _synopsis;
    [ObservableProperty] private string _review;
    [ObservableProperty] private CatalogItem _selectedSeries;
    [ObservableProperty] private string _volume;
    [ObservableProperty] private string? _titleError;
    [ObservableProperty] private string? _volumeError;
    [ObservableProperty] private string? _coverError;

    public BookEditorViewModel(BookDetails? book, IReadOnlyList<CatalogItem> catalog, IBookDialogs dialogs)
    {
        _dialogs = dialogs;
        _original = book;
        Reading = new(book?.Reading ?? new(), dialogs);
        _title = book?.Title ?? "";
        _synopsis = book?.Synopsis ?? "";
        _review = book?.Review ?? "";
        _volume = book?.VolumeNumber?.ToString() ?? "";
        Authors = Options(CatalogKind.Author, book?.Authors);
        Genres = Options(CatalogKind.Genre, book?.Genres);
        Series = [new(CatalogKind.Series, 0, "Sem coleção ou série", 0), .. catalog.Where(c => c.Kind == CatalogKind.Series)];
        _selectedSeries = Series.FirstOrDefault(s => s.Id == book?.Series?.Id) ?? Series[0];
        Covers = new((book?.Covers ?? []).Select(c => new CoverOption(c, null)));

        LabelOption[] Options(CatalogKind kind, IReadOnlyList<BookLabel>? links) =>
            catalog.Where(c => c.Kind == kind).Select(c => new LabelOption(c, links?.Any(l => l.Id == c.Id) == true)).ToArray();
    }

    public bool IsDirty => Reading.IsDirty || Title != (_original?.Title ?? "") || Volume != (_original?.VolumeNumber?.ToString() ?? "") ||
        Synopsis != (_original?.Synopsis ?? "") || Review != (_original?.Review ?? "") ||
        SelectedSeries.Id != (_original?.Series?.Id ?? 0) || Authors.Concat(Genres).Any(o => o.Changed) ||
        Covers.Count != (_original?.Covers.Count ?? 0) ||
        Covers.Any(c => c.Choice.Import is not null || c.Primary != (c.Choice.Id == _original?.PrimaryCover?.Id));

    partial void OnTitleChanged(string value) => TitleError = null;
    partial void OnVolumeChanged(string value) => VolumeError = null;
    partial void OnSelectedSeriesChanged(CatalogItem value) => VolumeError = null;

    public BookInput ToInput()
    {
        int? volume = null;
        if (!string.IsNullOrWhiteSpace(Volume))
        {
            if (!int.TryParse(Volume, out var number))
                throw new InvalidVolumeException();
            volume = number;
        }
        return new BookInput(Title, SelectedIds(Authors), SelectedIds(Genres),
            SelectedSeries.Id == 0 ? null : SelectedSeries.Id, volume, Covers.Select(c => c.Choice).ToArray(),
            Covers.Count == 0 ? null : Covers.IndexOf(Covers.Single(c => c.Primary)), Reading.ToProgress(), Reading.LossConfirmed,
            Synopsis, Review);
    }

    private static long[] SelectedIds(LabelOption[] options) =>
        options.Where(o => o.Selected).Select(o => o.Item.Id).ToArray();

    public void Add(CoverImage image) => Covers.Add(new CoverOption(null, image) { Primary = Covers.Count == 0 });

    [RelayCommand]
    private void MakePrimary(CoverOption choice)
    {
        foreach (var cover in Covers)
            cover.Primary = cover == choice;
    }

    [RelayCommand]
    private void RemoveCover(CoverOption choice)
    {
        if (!_dialogs.ConfirmCoverRemoval())
            return;

        Covers.Remove(choice);
        if (choice.Primary && Covers.Count > 0)
            MakePrimary(Covers[0]);
    }
}
