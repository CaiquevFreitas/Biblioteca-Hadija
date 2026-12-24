using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Domain.Tests;

public class BookTests
{
    [Fact]
    public void NewBookTrimsTitleAndStartsWithoutReadingData()
    {
        var book = new Book("  Águas de Março\t");
        Assert.Equal("Águas de Março", book.Title);
        Assert.Equal(ReadingStatus.NotStarted, book.Status);
        Assert.Equal(0, book.CurrentPage);
        Assert.Null(book.PageCount);
        Assert.Null(book.StartedAt);
        Assert.Null(book.FinishedAt);
        Assert.False(book.IsFavorite);
        Assert.Equal(DateTimeKind.Utc, book.CreatedAt.Kind);
        Assert.Equal(book.CreatedAt, book.UpdatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("\r\n\t")]
    [InlineData("")]
    [InlineData("A\0B")]
    public void InvalidTitleCannotBeCreatedOrReplaceValidData(string? title)
    {
        Assert.Throws<InvalidTitleException>(() => new Book(title));
        var book = new Book("Antigo");
        Assert.Throws<InvalidTitleException>(() => book.Rename(title));
        Assert.Equal("Antigo", book.Title);
        Assert.Equal(book.CreatedAt, book.UpdatedAt);
    }

    [Fact]
    public void LengthLimitAppliesAfterTrimming()
    {
        var title = new string('A', 250);
        var book = new Book($" {title} ");
        Assert.Equal(title, book.Title);
        Assert.Throws<InvalidTitleException>(() => book.Rename(title + "a"));
        Assert.Throws<InvalidTitleException>(() => new Book(title + "a"));
        book.Rename("  Novo ");
        Assert.Equal("Novo", book.Title);
    }
}
