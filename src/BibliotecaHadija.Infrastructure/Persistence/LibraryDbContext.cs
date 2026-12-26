using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BibliotecaHadija.Infrastructure.Persistence;

public sealed class LibraryDbContext(DbContextOptions<LibraryDbContext> options, LibraryAccess? access = null) : DbContext(options)
{
    private readonly IDisposable? _lease = access?.Enter();

    public override void Dispose()
    {
        try { base.Dispose(); }
        finally { _lease?.Dispose(); }
    }

    public override async ValueTask DisposeAsync()
    {
        try { await base.DisposeAsync(); }
        finally { _lease?.Dispose(); }
    }

    public DbSet<Book> Books => Set<Book>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder) =>
        builder.Properties<DateTime>().HaveConversion<UtcTimestamp>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ApplyConfiguration(new BookConfiguration());
        CatalogConfiguration.Configure(builder);
        RatingConfiguration.Configure(builder);
    }

    private sealed class UtcTimestamp() : ValueConverter<DateTime, string>(
        value => value.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
        text => DateTime.Parse(text, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind));
}
