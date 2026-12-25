using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Domain.Entities;

// A presença da marca com nota nula representa “Não se aplica”.
public sealed record CriterionMark(long CriterionId, decimal? Score);

public sealed class RatingValue
{
    private RatingValue(RatingMode mode, decimal finalScore, CriterionMark[] marks)
    {
        Mode = mode;
        FinalScore = finalScore;
        Marks = Array.AsReadOnly(marks);
    }

    public RatingMode Mode { get; }
    public decimal FinalScore { get; }
    public IReadOnlyList<CriterionMark> Marks { get; }

    public static RatingValue Direct(decimal score)
    {
        ValidateScore(score);
        return new(RatingMode.Direct, score, []);
    }

    public static RatingValue ByCriteria(IEnumerable<CriterionMark> marks)
    {
        var entries = marks.ToArray();
        var ids = new HashSet<long>();
        foreach (var mark in entries)
        {
            if (mark.CriterionId <= 0 || !ids.Add(mark.CriterionId))
                throw new ValidationException("Confira os critérios inválidos ou repetidos.");
            if (mark.Score is decimal score)
                ValidateScore(score);
        }
        var average = entries.Average(m => m.Score)
            ?? throw new ValidationException("Informe a nota de pelo menos um critério aplicável.");
        return new(RatingMode.Criteria, Math.Round(average, 1, MidpointRounding.AwayFromZero), entries);
    }

    private static void ValidateScore(decimal score)
    {
        if (score is < 0 or > 10 || decimal.Round(score, 1) != score)
            throw new ValidationException("Informe uma nota de 0 a 10 com até uma casa decimal.");
    }
}
