namespace BibliotecaHadija.Domain.Entities;

public sealed class Genre
{
    private Genre() { }

    public long Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
}
