using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Domain.Entities;

namespace BibliotecaHadija.Application.Catalog;

public enum CatalogKind { Author, Genre, Series }

public sealed record CatalogItem(CatalogKind Kind, long Id, string Name, int BookCount, string? Description = null);

public interface ICatalogRepository
{
    Task<IReadOnlyList<CatalogItem>> ListAsync(CancellationToken token);
    Task SaveAsync(CatalogKind kind, long? id, CatalogName name, string? description, CancellationToken token);
    Task DeleteAsync(CatalogKind kind, long id, CancellationToken token);
}

public sealed class CatalogService(ICatalogRepository repository)
{
    public Task<IReadOnlyList<CatalogItem>> ListAsync(CancellationToken token = default) =>
        repository.ListAsync(token);

    public Task SaveAsync(CatalogKind kind, long? id, string? name, string? description = null,
        CancellationToken token = default)
    {
        var value = new CatalogName(name);
        var notes = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (notes is not null && (kind != CatalogKind.Series || notes.Contains('\0') || !System.Text.Unicode.Utf16.IsValid(notes)))
            throw new ValidationException("Verifique a descrição da coleção ou série.");

        return repository.SaveAsync(kind, id, value, notes, token);
    }

    public Task DeleteAsync(CatalogItem item, bool confirmed, CancellationToken token = default) =>
        confirmed ? repository.DeleteAsync(item.Kind, item.Id, token) : Task.CompletedTask;
}
