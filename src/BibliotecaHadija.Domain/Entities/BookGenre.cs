namespace BibliotecaHadija.Domain.Entities;

public sealed class BookGenre(long bookId, long genreId)
{
    public long BookId { get; private set; } = bookId;
    public long GenreId { get; private set; } = genreId;
}
