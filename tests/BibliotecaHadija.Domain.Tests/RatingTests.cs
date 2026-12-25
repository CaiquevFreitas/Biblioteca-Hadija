using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Domain.Tests;

public sealed class RatingTests
{
    [Fact]
    public void DirectIncludesBothLimitsAndStoresTenths()
    {
        var rating = new BookRating(1, RatingValue.Direct(0));
        Assert.Equal(0, rating.DirectScoreTenths);
        rating.Change(RatingValue.Direct(9.7m), false);
        Assert.Equal(97, rating.DirectScoreTenths);
        Assert.Equal(9.7m, rating.ToValue().FinalScore);
        Assert.Equal(10m, RatingValue.Direct(10).FinalScore);
        foreach (var invalid in new[] { -0.1m, 10.1m, 9.01m })
        {
            Assert.Throws<ValidationException>(() => RatingValue.Direct(invalid));
            Assert.Throws<ValidationException>(() => RatingValue.ByCriteria([new(1, invalid)]));
        }
    }

    [Fact]
    public void CriteriaExcludeNotApplicableIncludeZeroAndRoundUpAtMidpoint()
    {
        var value = RatingValue.ByCriteria([new(1, 8), new(2, 6), new(3, null)]);
        Assert.Equal(7m, value.FinalScore);
        var rating = new BookRating(1, value);
        Assert.Null(rating.DirectScoreTenths);
        Assert.Null(Assert.Single(rating.Scores, s => s.IsNotApplicable).ScoreTenths);
        rating.Change(RatingValue.ByCriteria([new(1, 0), new(2, 8.1m)]), false);
        Assert.Equal(4.1m, rating.ToValue().FinalScore);
        Assert.Throws<ValidationException>(() => RatingValue.ByCriteria([]));
        Assert.Throws<ValidationException>(() => RatingValue.ByCriteria([new(1, null)]));
        Assert.Throws<ValidationException>(() => RatingValue.ByCriteria([new(1, 4), new(1, null)]));
        Assert.Throws<ValidationException>(() => RatingValue.ByCriteria([new(0, 5)]));
    }

    [Fact]
    public void SwitchingModeRequiresConfirmationAndClearsPreviousScores()
    {
        var rating = new BookRating(1, RatingValue.Direct(0));
        var value = RatingValue.ByCriteria([new(1, 8)]);
        Assert.Throws<ValidationException>(() => rating.Change(value, false));
        Assert.Equal(0, rating.DirectScoreTenths);
        rating.Change(value, true);
        Assert.Null(rating.DirectScoreTenths);
        Assert.Throws<ValidationException>(() => rating.Change(RatingValue.Direct(9), false));
        Assert.Equal(RatingMode.Criteria, rating.Mode);
        Assert.Single(rating.Scores);
        rating.Change(RatingValue.Direct(9), true);
        Assert.Empty(rating.Scores);
        Assert.Equal(90, rating.DirectScoreTenths);
    }
}
