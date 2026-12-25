using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Domain.Enums;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BibliotecaHadija.Presentation.ViewModels;

public partial class BookSearchViewModel : ObservableObject
{
    public BookLabel[] Authors { get; }
    public BookLabel[] Genres { get; }
    public BookLabel[] Series { get; }

    [ObservableProperty] private string _term;
    [ObservableProperty] private int _statusIndex;
    [ObservableProperty] private long _authorId;
    [ObservableProperty] private long _genreId;
    [ObservableProperty] private long _seriesId;
    [ObservableProperty] private bool _favoritesOnly;
    [ObservableProperty] private int _orderIndex;

    public BookSearchViewModel(IReadOnlyList<CatalogItem> catalog, BookSearch search)
    {
        Authors = Options(CatalogKind.Author, "Todos");
        Genres = Options(CatalogKind.Genre, "Todos");
        Series = Options(CatalogKind.Series, "Todas");
        _term = search.Term;
        _statusIndex = search.Status is { } status ? (int)status + 1 : 0;
        _authorId = Authors.FirstOrDefault(a => a.Id == search.AuthorId)?.Id ?? 0;
        _genreId = Genres.FirstOrDefault(g => g.Id == search.GenreId)?.Id ?? 0;
        _seriesId = Series.FirstOrDefault(s => s.Id == search.SeriesId)?.Id ?? 0;
        _favoritesOnly = search.FavoritesOnly;
        _orderIndex = (int)search.Order;

        BookLabel[] Options(CatalogKind kind, string all) =>
            [new(0, all), .. catalog.Where(c => c.Kind == kind).Select(c => new BookLabel(c.Id, c.Name))];
    }

    public BookSearch ToSearch() => new(Term, StatusIndex > 0 ? (ReadingStatus)(StatusIndex - 1) : null,
        AuthorId == 0 ? null : AuthorId, GenreId == 0 ? null : GenreId, SeriesId == 0 ? null : SeriesId,
        FavoritesOnly, (BookOrder)OrderIndex);
}
