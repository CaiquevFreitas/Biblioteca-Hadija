using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Domain.Tests;

public class ReadingTests
{
    private static readonly DateOnly Today = new(2026, 12, 25);

    [Fact]
    public void ProgressCanBeUnknownAndReachingLastPageDoesNotCompleteReading()
    {
        var book = new Book("Mar");
        book.SetReading(new(ReadingStatus.Reading, null, 120), Today);
        Assert.Null(book.Reading.Percentage);
        Assert.False(book.Reading.AtLastPage);
        book.SetReading(book.Reading with { PageCount = 300 }, Today);
        Assert.Equal(40m, book.Reading.Percentage);
        book.SetReading(book.Reading with { CurrentPage = 300 }, Today);
        Assert.True(book.Reading.AtLastPage);
        Assert.Equal(ReadingStatus.Reading, book.Status);
        Assert.Null(book.FinishedAt);
    }

    [Fact]
    public void CompletingAndChangingTotalWorksWithoutDates()
    {
        var book = new Book("Mar");
        book.SetReading(new(ReadingStatus.Read, null, 10), Today);
        Assert.Null(book.Reading.Percentage);
        Assert.Equal(10, book.CurrentPage);
        book.SetReading(book.Reading with { PageCount = 300 }, Today);
        Assert.Equal(300, book.CurrentPage);
        Assert.Equal(100m, book.Reading.Percentage);
        Assert.Null(book.FinishedAt);
        Assert.Null(book.StartedAt);
    }

    [Fact]
    public void ReturningToReadingAndResettingRequireConfirmationBeforeDataLoss()
    {
        var book = new Book("Mar");
        var start = Today.AddDays(-2);
        book.SetReading(new(ReadingStatus.Read, 300, 0, start, Today), Today);
        var resume = book.Reading with { Status = ReadingStatus.Reading, FinishedAt = null };
        Assert.Throws<InvalidReadingException>(() => book.SetReading(resume, Today));
        Assert.Equal(Today, book.FinishedAt);
        book.SetReading(resume, Today, confirmed: true);
        Assert.Equal(start, book.StartedAt);
        Assert.Equal(300, book.CurrentPage);
        Assert.Null(book.FinishedAt);
        var reset = new ReadingProgress(PageCount: 300);
        Assert.Throws<InvalidReadingException>(() => book.SetReading(reset, Today));
        Assert.Equal(resume, book.Reading);
        book.SetReading(reset, Today, confirmed: true);
        Assert.Equal(reset, book.Reading);
    }

    [Fact]
    public void InvalidProgressNeverReplacesPreviousState()
    {
        var book = new Book("Mar");
        var initial = new ReadingProgress(ReadingStatus.Reading, 300, 120, Today);
        book.SetReading(initial, Today);
        foreach (var invalid in new ReadingProgress[]
        {
            new(PageCount: 0), new(PageCount: -1), new(CurrentPage: 1), new(StartedAt: Today),
            new((ReadingStatus)99), new(ReadingStatus.Reading, null, -1),
            initial with { CurrentPage = 301 }, initial with { FinishedAt = Today },
            initial with { StartedAt = Today.AddDays(1) },
            new(ReadingStatus.Read, FinishedAt: Today.AddDays(1)),
            new(ReadingStatus.Read, StartedAt: Today, FinishedAt: Today.AddDays(-1))
        })
        {
            Assert.Throws<InvalidReadingException>(() => book.SetReading(invalid, Today, confirmed: true));
            Assert.Equal(initial, book.Reading);
        }
    }
}
