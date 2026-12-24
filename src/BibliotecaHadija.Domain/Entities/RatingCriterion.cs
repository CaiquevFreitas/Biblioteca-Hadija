namespace BibliotecaHadija.Domain.Entities;

public sealed class RatingCriterion
{
    private RatingCriterion() { }

    public long Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
}
