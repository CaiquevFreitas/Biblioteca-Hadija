namespace BibliotecaHadija.Domain.Entities;

public sealed class Author
{
    private Author() { }

    public Author(CatalogName name) => Update(name);

    public long Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;

    public void Update(CatalogName name)
    {
        Name = name.Value;
        NormalizedName = name.Normalized;
    }
}
