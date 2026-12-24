namespace BibliotecaHadija.Domain.Entities;

public sealed class CriterionScore
{
    private CriterionScore() { }

    public long BookRatingId { get; private set; }
    public long RatingCriterionId { get; private set; }
    public int? ScoreTenths { get; private set; }
    public bool IsNotApplicable { get; private set; }
}
