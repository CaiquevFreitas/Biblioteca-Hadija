namespace BibliotecaHadija.Domain.Entities;

public sealed class BookAuthor
{
    private BookAuthor() { }

    public long BookId { get; private set; }
    public long AuthorId { get; private set; }
}
