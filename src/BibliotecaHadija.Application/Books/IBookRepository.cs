using BibliotecaHadija.Domain.Entities;

namespace BibliotecaHadija.Application.Books;

public interface IBookRepository
{
    Task<IReadOnlyList<BookDetails>> SearchAsync(BookSearch search, CancellationToken cancellationToken);
    Task<BookDetails?> GetAsync(long id, CancellationToken cancellationToken);
    Task<Book?> FindAsync(long id, CancellationToken cancellationToken);
    Task SaveAsync(Book book, BookInput? input, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken);
}
