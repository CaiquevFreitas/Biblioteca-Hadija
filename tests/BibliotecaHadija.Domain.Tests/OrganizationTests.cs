using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Domain.Entities;

namespace BibliotecaHadija.Domain.Tests;

public class OrganizationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("\u0300")]
    [InlineData("Nome\0")]
    public void InvalidNamesAreRejected(string? name) =>
        Assert.Throws<ValidationException>(() => new CatalogName(name));

    [Theory]
    [InlineData(null, 2)]
    [InlineData(1L, 0)]
    [InlineData(2L, -1)]
    [InlineData(0L, null)]
    public void InvalidVolumeCannotChangePreviousSeries(long? seriesId, int? volume)
    {
        var book = new Book("Um");
        book.SetSeries(3, 2);
        Assert.Throws<InvalidVolumeException>(() => book.SetSeries(seriesId, volume));
        Assert.Equal(3, book.SeriesId);
        Assert.Equal(2, book.VolumeNumber);
    }
}
