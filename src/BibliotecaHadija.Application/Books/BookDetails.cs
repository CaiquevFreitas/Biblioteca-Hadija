using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Application.Books;

public enum BookOrder { TitleAscending, TitleDescending, Newest }

public sealed record BookSearch(string Term = "", ReadingStatus? Status = null, long? AuthorId = null,
    long? GenreId = null, long? SeriesId = null, bool FavoritesOnly = false, BookOrder Order = BookOrder.TitleAscending);

public sealed record BookLabel(long Id, string Name);
public sealed record CoverDetails(long Id, string RelativePath, bool IsPrimary);

public sealed record BookDetails(long Id, string Title, DateTime CreatedAt, DateTime UpdatedAt)
{
    public IReadOnlyList<BookLabel> Authors { get; init; } = [];
    public IReadOnlyList<BookLabel> Genres { get; init; } = [];
    public BookLabel? Series { get; init; }
    public int? VolumeNumber { get; init; }
    public IReadOnlyList<CoverDetails> Covers { get; init; } = [];
    public CoverDetails? PrimaryCover => Covers.FirstOrDefault(c => c.IsPrimary);
    public ReadingProgress Reading { get; init; } = new();
    public bool IsFavorite { get; init; }
    public string? Synopsis { get; init; }
    public string? Review { get; init; }
    public RatingValue? Rating { get; init; }
}

public sealed record CoverChoice(long? Id, CoverImage? Import);

public sealed record BookInput(string? Title, long[] AuthorIds, long[] GenreIds, long? SeriesId,
    int? VolumeNumber, IReadOnlyList<CoverChoice> Covers, int? PrimaryIndex,
    ReadingProgress? Reading = null, bool ReadingLossConfirmed = false,
    string? Synopsis = null, string? Review = null);
