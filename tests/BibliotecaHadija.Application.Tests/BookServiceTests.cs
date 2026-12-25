using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Application.Tests;

public class BookServiceTests
{
    [Fact]
    public async Task InvalidReadingAndUnconfirmedResetCannotBeSaved()
    {
        var repository = new TestRepository();
        var service = new BookService(repository);
        var input = new BookInput("Anterior", [], [], null, null, [], null, new(ReadingStatus.Reading, 300, 120));
        await service.SaveAsync(1, input);
        await Assert.ThrowsAsync<InvalidReadingException>(() =>
            service.SaveAsync(1, input with { Reading = new(ReadingStatus.Reading, 300, 301) }));
        var reset = input with { Reading = new(PageCount: 300) };
        await Assert.ThrowsAsync<InvalidReadingException>(() => service.SaveAsync(1, reset));
        Assert.Equal(1, repository.Writes);
        await service.SaveAsync(1, reset with { ReadingLossConfirmed = true });
        Assert.Equal(2, repository.Writes);
        await Assert.ThrowsAsync<BookNotFoundException>(() => service.ToggleFavoriteAsync(2));
        Assert.Throws<System.ComponentModel.DataAnnotations.ValidationException>(() =>
        {
            _ = service.SearchAsync(new(AuthorId: -1));
        });
    }

    [Fact]
    public async Task DuplicateLinksAndInvalidPrimaryAreRejectedBeforeSaving()
    {
        var repository = new TestRepository();
        var service = new BookService(repository);
        var valid = new BookInput("Luz", [1], [1], null, null, [new(1, null)], 0);
        foreach (var invalid in new[]
        {
            valid with { AuthorIds = [1, 1] }, valid with { GenreIds = [1, 1] },
            valid with { Covers = [new(1, null), new(1, null)] }, valid with { PrimaryIndex = null },
            valid with { PrimaryIndex = 1 }, valid with { Covers = [] }
        })
            await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(() => service.SaveAsync(1, invalid));
        Assert.Equal(0, repository.Writes);
    }

    [Fact]
    public void CoverLimitsIncludeBoundaries()
    {
        CoverImage.CheckSize(10_485_760);
        CoverImage.CheckDimensions(1, 1);
        CoverImage.CheckDimensions(6000, 4000);
        Assert.Throws<System.ComponentModel.DataAnnotations.ValidationException>(() => CoverImage.CheckSize(10_485_761));
        foreach (var (width, height) in new[] { (0, 1), (1, 0), (6001, 1), (1, 6001), (6000, 4001) })
            Assert.Throws<System.ComponentModel.DataAnnotations.ValidationException>(() => CoverImage.CheckDimensions(width, height));
    }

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
        private Book _book = new("Anterior");
        public Task<Book?> FindAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult(id == 1 ? _book : null);

        public Task<BookDetails?> GetAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult<BookDetails?>(id == 1 ? new(1, _book.Title, _book.CreatedAt, _book.UpdatedAt) : null);

        public Task SaveAsync(Book book, BookInput? input, CancellationToken cancellationToken)
        {
            _book = book;
            Writes++;
            return Task.CompletedTask;
        }

        public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken)
        {
            Writes++;
            return Task.FromResult(id == 1);
        }

        public Task<IReadOnlyList<BookDetails>> SearchAsync(BookSearch search, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
