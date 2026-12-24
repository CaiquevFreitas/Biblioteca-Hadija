namespace BibliotecaHadija.Domain.Entities;

public sealed class Series
{
    private Series() { }

    public long Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
}
