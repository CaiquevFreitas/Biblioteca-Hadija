using BibliotecaHadija.Domain.Entities;

namespace BibliotecaHadija.Application.Books;

public interface IBookRepository
{
    Task<IReadOnlyList<BookDetails>> ListAsync(CancellationToken cancellationToken);
    Task<Book?> FindAsync(long id, CancellationToken cancellationToken);
    Task SaveAsync(Book book, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken);
}
