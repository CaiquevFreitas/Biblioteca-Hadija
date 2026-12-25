using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Ratings;
using BibliotecaHadija.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaHadija.Infrastructure.Persistence.Repositories;

internal sealed class RatingRepository(IDbContextFactory<LibraryDbContext> factory) : IRatingRepository
{
    public Task SaveAsync(long bookId, RatingValue value, bool modeChangeConfirmed, CancellationToken token) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(token);
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            if (!await db.Books.AnyAsync(b => b.Id == bookId, token))
                throw new BookNotFoundException();

            var rating = await db.Set<BookRating>().Include(r => r.Scores)
                .SingleOrDefaultAsync(r => r.BookId == bookId, token);
            var added = value.Marks.Select(m => m.CriterionId)
                .Except(rating?.Scores.Select(s => s.RatingCriterionId) ?? []).ToArray();
            if (added.Length > 0 && await db.Set<RatingCriterion>()
                    .CountAsync(c => c.IsActive && added.Contains(c.Id), token) != added.Length)
                throw new ValidationException("Um critério está indisponível. Reabra o livro para atualizar a lista.");

            if (rating is null)
                db.Add(new BookRating(bookId, value));
            else
                rating.Change(value, modeChangeConfirmed);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }, token);

    public Task RemoveAsync(long bookId, CancellationToken token) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(token);
            if (await db.Set<BookRating>().Where(r => r.BookId == bookId).ExecuteDeleteAsync(token) == 0)
                throw new ValidationException("Avaliação não encontrada. Reabra o livro.");
        }, token);
}
