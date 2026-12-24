using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Domain.Entities;

namespace BibliotecaHadija.Application.Tests;

public class BookServiceTests
{
    [Fact]
    public async Task InvalidInputDoesNotReachStorage()
    {
        var repository = new TestRepository();
        var service = new BookService(repository);
        await Assert.ThrowsAsync<InvalidTitleException>(() => service.CreateAsync(" "));
        await Assert.ThrowsAsync<InvalidTitleException>(() => service.UpdateAsync(1, new string('x', 251)));
        Assert.Equal(0, repository.Writes);
        Assert.Equal("Anterior", (await service.GetAsync(1)).Title);
    }

    [Fact]
    public async Task DeletingRequiresPositiveConfirmation()
    {
        var repository = new TestRepository();
        var service = new BookService(repository);
        await service.DeleteAsync(1, confirmed: false);
        Assert.Equal(0, repository.Writes);
        await service.DeleteAsync(1, confirmed: true);
        Assert.Equal(1, repository.Writes);
    }

    [Fact]
    public async Task MissingBookCannotBeReadUpdatedOrDeleted()
    {
        var service = new BookService(new TestRepository());
        await Assert.ThrowsAsync<BookNotFoundException>(() => service.GetAsync(2));
        await Assert.ThrowsAsync<BookNotFoundException>(() => service.UpdateAsync(2, "Outro"));
        await Assert.ThrowsAsync<BookNotFoundException>(() => service.DeleteAsync(2, true));
    }

    [Fact]
    public async Task CreateAndRenameReturnTrimmedDetails()
    {
        var repository = new TestRepository();
        var service = new BookService(repository);
        Assert.Equal("Novo", (await service.CreateAsync(" Novo ")).Title);
        Assert.Equal("Editado", (await service.UpdateAsync(1, " Editado ")).Title);
        Assert.Equal(2, repository.Writes);
    }

    private sealed class TestRepository : IBookRepository
    {
        public int Writes { get; private set; }
        public Task<Book?> FindAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult(id == 1 ? new Book("Anterior") : null);

        public Task SaveAsync(Book book, CancellationToken cancellationToken)
        {
            Writes++;
            return Task.CompletedTask;
        }

        public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken)
        {
            Writes++;
            return Task.FromResult(id == 1);
        }

        public Task<IReadOnlyList<BookDetails>> ListAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
