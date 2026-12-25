namespace BibliotecaHadija.Domain.Entities;

public sealed class CriterionScore
{
    private CriterionScore() { }

    internal CriterionScore(long criterionId, decimal? score)
    {
        RatingCriterionId = criterionId;
        SetScore(score);
    }

    internal void SetScore(decimal? score)
    {
        ScoreTenths = (int?)(score * 10);
        IsNotApplicable = score is null;
    }

    public long BookRatingId { get; private set; }
    public long RatingCriterionId { get; private set; }
    public int? ScoreTenths { get; private set; }
    public bool IsNotApplicable { get; private set; }
}
