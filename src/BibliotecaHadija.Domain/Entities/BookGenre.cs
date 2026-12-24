namespace BibliotecaHadija.Domain.Entities;

public sealed class BookGenre
{
    private BookGenre() { }

    public long BookId { get; private set; }
    public long GenreId { get; private set; }
}
