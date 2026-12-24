using BibliotecaHadija.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaHadija.Infrastructure.Persistence.Configurations;

internal static class CatalogConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<Author>().ToTable("Authors").HasIndex(a => a.NormalizedName).IsUnique();
        model.Entity<Genre>().ToTable("Genres").HasIndex(g => g.NormalizedName).IsUnique();
        model.Entity<Series>().ToTable("Series").HasIndex(s => s.NormalizedName).IsUnique();

        var authors = model.Entity<BookAuthor>().ToTable("BookAuthors");
        authors.HasKey(a => new { a.BookId, a.AuthorId });
        authors.HasOne<Book>().WithMany().HasForeignKey(a => a.BookId).OnDelete(DeleteBehavior.Cascade);
        authors.HasOne<Author>().WithMany().HasForeignKey(a => a.AuthorId).OnDelete(DeleteBehavior.Cascade);

        var genres = model.Entity<BookGenre>().ToTable("BookGenres");
        genres.HasKey(g => new { g.BookId, g.GenreId });
        genres.HasOne<Book>().WithMany().HasForeignKey(g => g.BookId).OnDelete(DeleteBehavior.Cascade);
        genres.HasOne<Genre>().WithMany().HasForeignKey(g => g.GenreId).OnDelete(DeleteBehavior.Cascade);

        var covers = model.Entity<BookCover>().ToTable("BookCovers", table =>
            table.HasCheckConstraint("CK_BookCovers_Primary", "IsPrimary IN (0, 1)"));
        covers.HasOne<Book>().WithMany().HasForeignKey(c => c.BookId).OnDelete(DeleteBehavior.Cascade);
        covers.Property(c => c.IsPrimary).HasDefaultValue(false);
        covers.HasIndex(c => c.RelativePath).IsUnique();
        covers.HasIndex(c => c.BookId, "IX_BookCovers_BookId");
        covers.HasIndex(c => c.BookId, "IX_BookCovers_Primary").IsUnique().HasFilter("IsPrimary = 1");
    }
}
