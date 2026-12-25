using BibliotecaHadija.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaHadija.Infrastructure.Persistence.Configurations;

internal static class RatingConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        var ratings = model.Entity<BookRating>().ToTable("BookRatings", table =>
            table.HasCheckConstraint("CK_BookRatings_Mode",
                "(Mode = 0 AND typeof(DirectScoreTenths) = 'integer' AND DirectScoreTenths BETWEEN 0 AND 100) " +
                "OR (Mode = 1 AND DirectScoreTenths IS NULL)"));
        ratings.HasOne<Book>().WithOne().HasForeignKey<BookRating>(r => r.BookId).OnDelete(DeleteBehavior.Cascade);

        var criteria = model.Entity<RatingCriterion>().ToTable("RatingCriteria", table =>
            table.HasCheckConstraint("CK_RatingCriteria_Active", "IsActive IN (0, 1)"));
        criteria.HasIndex(c => c.NormalizedName).IsUnique();
        criteria.Property(c => c.IsActive).HasDefaultValue(true);

        var scores = model.Entity<CriterionScore>().ToTable("CriterionScores", table =>
            table.HasCheckConstraint("CK_CriterionScores_Value",
                "(IsNotApplicable = 0 AND typeof(ScoreTenths) = 'integer' AND ScoreTenths BETWEEN 0 AND 100) " +
                "OR (IsNotApplicable = 1 AND ScoreTenths IS NULL)"));
        scores.HasKey(s => new { s.BookRatingId, s.RatingCriterionId });
        scores.Property(s => s.IsNotApplicable).HasDefaultValue(false);
        scores.HasOne<BookRating>().WithMany(r => r.Scores).HasForeignKey(s => s.BookRatingId).OnDelete(DeleteBehavior.Cascade);
        scores.HasOne<RatingCriterion>().WithMany().HasForeignKey(s => s.RatingCriterionId).OnDelete(DeleteBehavior.Restrict);
    }
}
