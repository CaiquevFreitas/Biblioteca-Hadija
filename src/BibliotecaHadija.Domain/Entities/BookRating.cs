using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Domain.Entities;

public sealed class BookRating
{
    private BookRating() { }

    public long Id { get; private set; }
    public long BookId { get; private set; }
    public RatingMode Mode { get; private set; }
    public int? DirectScoreTenths { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
}
