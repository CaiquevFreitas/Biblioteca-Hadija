using System.Globalization;
using System.Text;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaHadija.Infrastructure.Persistence.Repositories;

// O provedor SQLite executa E/S síncrona mesmo nas APIs Async.
internal sealed class BookRepository(IDbContextFactory<LibraryDbContext> factory) : IBookRepository
{
    public Task<IReadOnlyList<BookDetails>> ListAsync(CancellationToken cancellationToken) =>
        Task.Run<IReadOnlyList<BookDetails>>(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            return await db.Books.AsNoTracking()
                .OrderBy(b => EF.Property<string>(b, "NormalizedTitle")).ThenBy(b => b.Id)
                .Select(b => new BookDetails(b.Id, b.Title, b.CreatedAt, b.UpdatedAt))
                .ToListAsync(cancellationToken);
        }, cancellationToken);

    public Task<Book?> FindAsync(long id, CancellationToken cancellationToken) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            return await db.Books.AsNoTracking().SingleOrDefaultAsync(b => b.Id == id, cancellationToken);
        }, cancellationToken);

    public Task SaveAsync(Book book, CancellationToken cancellationToken) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            var entry = db.Attach(book);
            if (entry.State != EntityState.Added)
            {
                entry.Property(b => b.Title).IsModified = true;
                entry.Property(b => b.UpdatedAt).IsModified = true;
            }
            entry.Property<string>("NormalizedTitle").CurrentValue = Normalize(book.Title);
            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            return await db.Books.Where(b => b.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;
        }, cancellationToken);

    private static string Normalize(string value)
    {
        var result = new StringBuilder();
        foreach (var rune in value.Trim().Normalize(NormalizationForm.FormD).EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) != UnicodeCategory.NonSpacingMark)
                result.Append(rune);
        }

        return result.ToString().ToUpperInvariant().Normalize();
    }
}
