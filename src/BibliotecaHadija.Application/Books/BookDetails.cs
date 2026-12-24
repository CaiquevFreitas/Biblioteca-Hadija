namespace BibliotecaHadija.Application.Books;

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
}

public sealed record CoverChoice(long? Id, CoverImage? Import);

public sealed record BookInput(string? Title, long[] AuthorIds, long[] GenreIds, long? SeriesId,
    int? VolumeNumber, IReadOnlyList<CoverChoice> Covers, int? PrimaryIndex);
