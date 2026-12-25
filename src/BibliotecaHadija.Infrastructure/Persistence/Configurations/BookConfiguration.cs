using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BibliotecaHadija.Infrastructure.Persistence.Configurations;

internal sealed class BookConfiguration : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> book)
    {
        book.ToTable("Books", table =>
        {
            table.HasCheckConstraint("CK_Books_Title", $"length(trim(Title)) BETWEEN 1 AND {Book.MaxTitleLength}");
            table.HasCheckConstraint("CK_Books_Pages",
                "PageCount > 0 AND CurrentPage >= 0 AND CurrentPage <= PageCount");
            table.HasCheckConstraint("CK_Books_Status", "Status IN (0, 1, 2)");
            table.HasCheckConstraint("CK_Books_Favorite", "IsFavorite IN (0, 1)");
            table.HasCheckConstraint("CK_Books_Volume",
                "VolumeNumber IS NULL OR (SeriesId IS NOT NULL AND VolumeNumber > 0)");
        });
        book.Ignore(b => b.Reading);
        book.Property(b => b.Title).HasMaxLength(Book.MaxTitleLength);
        book.Property<string>("NormalizedTitle").IsRequired();
        book.Property(b => b.CurrentPage).HasDefaultValue(0);
        book.Property(b => b.Status).HasDefaultValue(ReadingStatus.NotStarted);
        book.Property(b => b.IsFavorite).HasDefaultValue(false);
        book.HasOne<Series>().WithMany().HasForeignKey(b => b.SeriesId).OnDelete(DeleteBehavior.Restrict);
        book.HasIndex("NormalizedTitle");
        book.HasIndex(b => b.Status);
        book.HasIndex(b => b.IsFavorite);
        book.HasIndex(b => b.FinishedAt);
    }
}
