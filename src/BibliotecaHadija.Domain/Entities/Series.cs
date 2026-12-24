namespace BibliotecaHadija.Domain.Entities;

public sealed class Series
{
    private Series() { }

    public Series(CatalogName name, string? description) => Update(name, description);

    public long Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string? Description { get; private set; }

    public void Update(CatalogName name, string? description)
    {
        Name = name.Value;
        NormalizedName = name.Normalized;
        Description = description;
    }
}
