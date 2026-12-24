using BibliotecaHadija.Domain.Entities;

namespace BibliotecaHadija.Application.Books;

public sealed class BookService(IBookRepository repository)
{
    public Task<IReadOnlyList<BookDetails>> ListAsync(CancellationToken cancellationToken = default) =>
        repository.ListAsync(cancellationToken);

    public async Task<BookDetails> GetAsync(long id, CancellationToken cancellationToken = default) =>
        ToDetails(await FindAsync(id, cancellationToken));

    public async Task<BookDetails> CreateAsync(string? title, CancellationToken cancellationToken = default)
    {
        var book = new Book(title);
        await repository.SaveAsync(book, cancellationToken);
        return ToDetails(book);
    }

    public async Task<BookDetails> UpdateAsync(long id, string? title, CancellationToken cancellationToken = default)
    {
        var book = await FindAsync(id, cancellationToken);
        book.Rename(title);
        await repository.SaveAsync(book, cancellationToken);
        return ToDetails(book);
    }

    public async Task DeleteAsync(long id, bool confirmed, CancellationToken cancellationToken = default)
    {
        if (!confirmed)
            return;

        if (!await repository.DeleteAsync(id, cancellationToken))
            throw new BookNotFoundException();
    }

    private async Task<Book> FindAsync(long id, CancellationToken cancellationToken) =>
        await repository.FindAsync(id, cancellationToken) ?? throw new BookNotFoundException();

    private static BookDetails ToDetails(Book book) =>
        new(book.Id, book.Title, book.CreatedAt, book.UpdatedAt);
}

public sealed class BookNotFoundException() : Exception("Livro não encontrado. Atualize a lista e tente novamente.");
