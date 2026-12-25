using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Domain.Entities;

namespace BibliotecaHadija.Application.Books;

public sealed class BookService(IBookRepository repository)
{
    public Task<IReadOnlyList<BookDetails>> ListAsync(CancellationToken cancellationToken = default) =>
        SearchAsync(new(), cancellationToken);

    public Task<IReadOnlyList<BookDetails>> SearchAsync(BookSearch search, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(search.Order) || search.Status is { } status && !Enum.IsDefined(status) ||
            search.AuthorId is <= 0 || search.GenreId is <= 0 || search.SeriesId is <= 0 ||
            search.Term.Contains('\0') || !System.Text.Unicode.Utf16.IsValid(search.Term))
            throw new ValidationException("Confira o texto da pesquisa e os filtros selecionados.");

        return repository.SearchAsync(search, cancellationToken);
    }

    public async Task ToggleFavoriteAsync(long id, CancellationToken cancellationToken = default)
    {
        var book = await FindAsync(id, cancellationToken);
        book.ToggleFavorite();
        await repository.SaveAsync(book, null, cancellationToken);
    }

    public async Task<BookDetails> GetAsync(long id, CancellationToken cancellationToken = default) =>
        await repository.GetAsync(id, cancellationToken) ?? throw new BookNotFoundException();

    public async Task<BookDetails> CreateAsync(string? title, CancellationToken cancellationToken = default)
    {
        var book = new Book(title);
        await repository.SaveAsync(book, null, cancellationToken);
        return ToDetails(book);
    }

    public async Task<BookDetails> UpdateAsync(long id, string? title, CancellationToken cancellationToken = default)
    {
        var book = await FindAsync(id, cancellationToken);
        book.Rename(title);
        await repository.SaveAsync(book, null, cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<long> SaveAsync(long? id, BookInput input, CancellationToken token = default)
    {
        var book = id is null ? new Book(input.Title) : await FindAsync(id.Value, token);
        if (id.HasValue)
            book.Rename(input.Title);
        book.SetSeries(input.SeriesId, input.VolumeNumber);
        book.SetTexts(input.Synopsis, input.Review);
        if (input.Reading is { } reading)
            book.SetReading(reading, DateOnly.FromDateTime(DateTime.Today), input.ReadingLossConfirmed);
        ValidateLinks(input.AuthorIds);
        ValidateLinks(input.GenreIds);

        var covers = input.Covers;
        if (covers.Any(c => (c.Id is null) == (c.Import is null)) ||
            (covers.Count == 0 ? input.PrimaryIndex.HasValue :
                input.PrimaryIndex is null or < 0 || input.PrimaryIndex >= covers.Count))
            throw new ValidationException("Escolha uma única capa principal entre as imagens adicionadas.");
        ValidateLinks(covers.Where(c => c.Id.HasValue).Select(c => c.Id!.Value));
        await repository.SaveAsync(book, input, token);
        return book.Id;
    }

    private static void ValidateLinks(IEnumerable<long> ids)
    {
        var unique = new HashSet<long>();
        if (ids.Any(id => id <= 0 || !unique.Add(id)))
            throw new ValidationException("Remova os vínculos inválidos ou repetidos.");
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
