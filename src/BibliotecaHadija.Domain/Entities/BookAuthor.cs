namespace BibliotecaHadija.Domain.Entities;

public sealed class BookAuthor(long bookId, long authorId)
{
    public long BookId { get; private set; } = bookId;
    public long AuthorId { get; private set; } = authorId;
}
