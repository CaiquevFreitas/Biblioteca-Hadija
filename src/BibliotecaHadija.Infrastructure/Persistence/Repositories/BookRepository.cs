using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Infrastructure.Files;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaHadija.Infrastructure.Persistence.Repositories;

// O provedor SQLite executa E/S síncrona mesmo nas APIs Async.
internal sealed class BookRepository(IDbContextFactory<LibraryDbContext> factory, CoverFiles files) : IBookRepository
{
    public Task<IReadOnlyList<BookDetails>> ListAsync(CancellationToken cancellationToken) =>
        QueryAsync(null, cancellationToken);

    public async Task<BookDetails?> GetAsync(long id, CancellationToken cancellationToken) =>
        (await QueryAsync(id, cancellationToken)).SingleOrDefault();

    private Task<IReadOnlyList<BookDetails>> QueryAsync(long? id, CancellationToken token) =>
        Task.Run<IReadOnlyList<BookDetails>>(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(token);
            return await db.Books.AsNoTracking().AsSplitQuery()
                .Where(b => id == null || b.Id == id)
                .OrderBy(b => EF.Property<string>(b, "NormalizedTitle")).ThenBy(b => b.Id)
                .Select(b => new BookDetails(b.Id, b.Title, b.CreatedAt, b.UpdatedAt)
                {
                    Authors = (from link in db.Set<BookAuthor>()
                               join a in db.Set<Author>() on link.AuthorId equals a.Id
                               where link.BookId == b.Id orderby a.NormalizedName
                               select new BookLabel(a.Id, a.Name)).ToArray(),
                    Genres = (from link in db.Set<BookGenre>()
                              join g in db.Set<Genre>() on link.GenreId equals g.Id
                              where link.BookId == b.Id orderby g.NormalizedName
                              select new BookLabel(g.Id, g.Name)).ToArray(),
                    Series = db.Set<Series>().Where(s => s.Id == b.SeriesId)
                        .Select(s => new BookLabel(s.Id, s.Name)).FirstOrDefault(),
                    VolumeNumber = b.VolumeNumber,
                    Covers = db.Set<BookCover>().Where(c => c.BookId == b.Id)
                        .OrderByDescending(c => c.IsPrimary).ThenBy(c => c.Id)
                        .Select(c => new CoverDetails(c.Id, c.RelativePath, c.IsPrimary)).ToArray()
                }).ToListAsync(token);
        }, token);

    public Task<Book?> FindAsync(long id, CancellationToken cancellationToken) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            return await db.Books.AsNoTracking().SingleOrDefaultAsync(b => b.Id == id, cancellationToken);
        }, cancellationToken);

    public Task SaveAsync(Book book, BookInput? input, CancellationToken cancellationToken) =>
        Task.Run(async () =>
        {
            var pending = new List<string>();
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                var entry = db.Attach(book);
                if (entry.State != EntityState.Added)
                {
                    entry.Property(b => b.Title).IsModified = true;
                    entry.Property(b => b.UpdatedAt).IsModified = true;
                    if (input is not null)
                    {
                        entry.Property(b => b.SeriesId).IsModified = true;
                        entry.Property(b => b.VolumeNumber).IsModified = true;
                    }
                }
                entry.Property<string>("NormalizedTitle").CurrentValue = CatalogName.Normalize(book.Title);
                if (input?.SeriesId is long seriesId && !await db.Set<Series>().AnyAsync(s => s.Id == seriesId, cancellationToken))
                    throw MissingLink();
                await db.SaveChangesAsync(cancellationToken);

                if (input is not null)
                {
                    await ReplaceLinksAsync(db, book.Id, input, cancellationToken);
                    await SaveCoversAsync(db, book.Id, input, pending, cancellationToken);
                    await db.SaveChangesAsync(cancellationToken);
                }
                await transaction.CommitAsync(cancellationToken);
            }
            finally
            {
                files.Clean(db, pending);
            }
        }, cancellationToken);

    private static async Task ReplaceLinksAsync(LibraryDbContext db, long id, BookInput input, CancellationToken token)
    {
        if (await db.Set<Author>().CountAsync(a => input.AuthorIds.Contains(a.Id), token) != input.AuthorIds.Length ||
            await db.Set<Genre>().CountAsync(g => input.GenreIds.Contains(g.Id), token) != input.GenreIds.Length)
            throw MissingLink();

        await db.Set<BookAuthor>().Where(a => a.BookId == id).ExecuteDeleteAsync(token);
        await db.Set<BookGenre>().Where(g => g.BookId == id).ExecuteDeleteAsync(token);
        db.AddRange(input.AuthorIds.Select(authorId => new BookAuthor(id, authorId)));
        db.AddRange(input.GenreIds.Select(genreId => new BookGenre(id, genreId)));
    }

    private async Task SaveCoversAsync(LibraryDbContext db, long id, BookInput input, List<string> pending,
        CancellationToken token)
    {
        var existing = await db.Set<BookCover>().Where(c => c.BookId == id).ToDictionaryAsync(c => c.Id, token);
        // Liberar o índice único parcial antes de promover outra capa na mesma transação.
        foreach (var cover in existing.Values)
            cover.SetPrimary(false);
        await db.SaveChangesAsync(token);

        for (var i = 0; i < input.Covers.Count; i++)
        {
            var choice = input.Covers[i];
            if (choice.Import is { } image)
            {
                var path = await files.StoreAsync(image, pending, token);
                var added = new BookCover(id, path);
                added.SetPrimary(i == input.PrimaryIndex);
                db.Add(added);
            }
            else if (choice.Id is long key && existing.Remove(key, out var cover))
                cover.SetPrimary(i == input.PrimaryIndex);
            else
                throw MissingLink();
        }
        pending.AddRange(existing.Values.Select(c => c.RelativePath));
        files.ScheduleRemoval(existing.Values.Select(c => c.RelativePath));
        db.RemoveRange(existing.Values);
    }

    private static ValidationException MissingLink() =>
        new("Um dos vínculos não existe mais. Reabra o cadastro e confira as seleções.");

    public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            List<string> pending;
            bool deleted;
            await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
            {
                pending = await db.Set<BookCover>().Where(c => c.BookId == id)
                    .Select(c => c.RelativePath).ToListAsync(cancellationToken);
                files.ScheduleRemoval(pending);
                deleted = await db.Books.Where(b => b.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;
                await transaction.CommitAsync(cancellationToken);
            }
            files.Clean(db, pending);
            return deleted;
        }, cancellationToken);
}
