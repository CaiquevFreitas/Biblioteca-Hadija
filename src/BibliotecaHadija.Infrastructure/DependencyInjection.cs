using BibliotecaHadija.Application.Backup;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Application.Ratings;
using BibliotecaHadija.Application.Statistics;
using BibliotecaHadija.Infrastructure.Backup;
using BibliotecaHadija.Infrastructure.Files;
using BibliotecaHadija.Infrastructure.Persistence;
using BibliotecaHadija.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BibliotecaHadija.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddLibrary(this IServiceCollection services, string root)
    {
        var paths = new LibraryPaths(root);
        services.AddSingleton(paths);
        services.AddSingleton<LibraryAccess>();
        services.AddSingleton<IBackupStore, BackupStore>();
        services.AddSingleton<BackupService>();
        services.AddDbContextFactory<LibraryDbContext>(options => options.UseSqlite(
            new SqliteConnectionStringBuilder
            {
                DataSource = paths.Database,
                ForeignKeys = true,
                Pooling = false,
                DefaultTimeout = 5
            }.ToString()));
        services.AddSingleton<LibraryStorage>();
        services.AddSingleton<CoverFiles>();
        services.AddSingleton<ICoverFiles>(s => s.GetRequiredService<CoverFiles>());
        services.AddSingleton<ICatalogRepository, CatalogRepository>();
        services.AddSingleton<CatalogService>();
        services.AddSingleton<IBookRepository, BookRepository>();
        services.AddSingleton<BookService>();
        services.AddSingleton<IRatingRepository, RatingRepository>();
        services.AddSingleton<RatingService>();
        services.AddSingleton<IStatisticsQuery, StatisticsQuery>();
        return services;
    }
}
