using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaHadija.Infrastructure.Persistence.Repositories;

internal sealed class CatalogRepository(IDbContextFactory<LibraryDbContext> factory) : ICatalogRepository
{
    public Task<IReadOnlyList<CatalogItem>> ListAsync(CancellationToken token) =>
        Task.Run<IReadOnlyList<CatalogItem>>(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(token);
            var authors = db.Set<Author>().OrderBy(a => a.NormalizedName).Select(a =>
                new CatalogItem(CatalogKind.Author, a.Id, a.Name, db.Set<BookAuthor>().Count(b => b.AuthorId == a.Id), null));
            var genres = db.Set<Genre>().OrderBy(g => g.NormalizedName).Select(g =>
                new CatalogItem(CatalogKind.Genre, g.Id, g.Name, db.Set<BookGenre>().Count(b => b.GenreId == g.Id), null));
            var series = db.Set<Series>().OrderBy(s => s.NormalizedName).Select(s =>
                new CatalogItem(CatalogKind.Series, s.Id, s.Name, db.Books.Count(b => b.SeriesId == s.Id), s.Description));

            return [.. await authors.ToListAsync(token), .. await genres.ToListAsync(token), .. await series.ToListAsync(token)];
        }, token);

    public Task SaveAsync(CatalogKind kind, long? id, CatalogName name, string? description, CancellationToken token) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(token);
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var duplicate = kind switch
            {
                CatalogKind.Author => await db.Set<Author>().AnyAsync(a => a.Id != id && a.NormalizedName == name.Normalized, token),
                CatalogKind.Genre => await db.Set<Genre>().AnyAsync(g => g.Id != id && g.NormalizedName == name.Normalized, token),
                CatalogKind.Series => await db.Set<Series>().AnyAsync(s => s.Id != id && s.NormalizedName == name.Normalized, token),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            if (duplicate)
                throw new ValidationException("Já existe um cadastro com esse nome nesta categoria. Escolha outro nome.");

            switch (kind)
            {
                case CatalogKind.Author:
                    if (id is null) db.Add(new Author(name));
                    else (await db.FindAsync<Author>([id], token) ?? throw Missing()).Update(name);
                    break;
                case CatalogKind.Genre:
                    if (id is null) db.Add(new Genre(name));
                    else (await db.FindAsync<Genre>([id], token) ?? throw Missing()).Update(name);
                    break;
                case CatalogKind.Series:
                    if (id is null) db.Add(new Series(name, description));
                    else (await db.FindAsync<Series>([id], token) ?? throw Missing()).Update(name, description);
                    break;
            }
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }, token);

    public Task DeleteAsync(CatalogKind kind, long id, CancellationToken token) =>
        Task.Run(async () =>
        {
            await using var db = await factory.CreateDbContextAsync(token);
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            if (kind == CatalogKind.Series)
            {
                await db.Books.Where(b => b.SeriesId == id).ExecuteUpdateAsync(update => update
                    .SetProperty(b => b.SeriesId, (long?)null)
                    .SetProperty(b => b.VolumeNumber, (int?)null)
                    .SetProperty(b => b.UpdatedAt, DateTime.UtcNow), token);
            }
            var count = kind switch
            {
                CatalogKind.Author => await db.Set<Author>().Where(a => a.Id == id).ExecuteDeleteAsync(token),
                CatalogKind.Genre => await db.Set<Genre>().Where(g => g.Id == id).ExecuteDeleteAsync(token),
                CatalogKind.Series => await db.Set<Series>().Where(s => s.Id == id).ExecuteDeleteAsync(token),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            if (count == 0)
                throw Missing();
            await transaction.CommitAsync(token);
        }, token);

    private static ValidationException Missing() => new("Cadastro não encontrado. Atualize a lista.");
}
