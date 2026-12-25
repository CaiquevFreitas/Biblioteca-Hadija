namespace BibliotecaHadija.Domain.Entities;

public sealed class RatingCriterion
{
    private RatingCriterion() { }

    public RatingCriterion(CatalogName name)
    {
        Update(name);
        IsActive = true;
    }

    public void Update(CatalogName name)
    {
        Name = name.Value;
        NormalizedName = name.Normalized;
    }

    public void SetActive(bool active) => IsActive = active;

    public long Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
}
