using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Domain.Entities;

public sealed class BookRating
{
    private BookRating() { }

    private readonly List<CriterionScore> _scores = [];

    public BookRating(long bookId, RatingValue value)
    {
        BookId = bookId;
        Apply(value);
        CreatedAt = UpdatedAt;
    }

    public long Id { get; private set; }
    public long BookId { get; private set; }
    public RatingMode Mode { get; private set; }
    public int? DirectScoreTenths { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public IReadOnlyCollection<CriterionScore> Scores => _scores.AsReadOnly();

    public RatingValue ToValue() => Mode == RatingMode.Direct
        ? RatingValue.Direct(DirectScoreTenths!.Value / 10m)
        : RatingValue.ByCriteria(_scores.Select(s => new CriterionMark(s.RatingCriterionId, s.ScoreTenths / 10m)));

    public void Change(RatingValue value, bool modeChangeConfirmed)
    {
        if (Mode != value.Mode && !modeChangeConfirmed)
            throw new ValidationException("Confirme a substituição da avaliação anterior.");
        Apply(value);
    }

    private void Apply(RatingValue value)
    {
        Mode = value.Mode;
        DirectScoreTenths = Mode == RatingMode.Direct ? (int)(value.FinalScore * 10) : null;
        var remaining = value.Marks.ToDictionary(m => m.CriterionId);
        foreach (var score in _scores.ToArray())
        {
            if (remaining.Remove(score.RatingCriterionId, out var mark))
                score.SetScore(mark.Score);
            else
                _scores.Remove(score);
        }
        foreach (var mark in remaining.Values)
            _scores.Add(new CriterionScore(mark.CriterionId, mark.Score));
        UpdatedAt = DateTime.UtcNow;
    }
}
