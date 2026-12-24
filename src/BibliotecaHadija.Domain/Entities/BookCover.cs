namespace BibliotecaHadija.Domain.Entities;

public sealed class BookCover
{
    private BookCover() { }

    public BookCover(long bookId, string relativePath)
    {
        BookId = bookId;
        RelativePath = relativePath;
        CreatedAt = DateTime.UtcNow;
    }

    public long Id { get; private set; }
    public long BookId { get; private set; }
    public string RelativePath { get; private set; } = string.Empty;
    public bool IsPrimary { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public void SetPrimary(bool primary) => IsPrimary = primary;
}
