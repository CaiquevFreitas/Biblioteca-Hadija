using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;
using BibliotecaHadija.Infrastructure.Files;
using BibliotecaHadija.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BibliotecaHadija.Infrastructure.Backup;

internal static class BackupValidation
{
    private static LibraryDbContext Connect(string file, SqliteOpenMode mode) =>
        new(new DbContextOptionsBuilder<LibraryDbContext>().UseSqlite(new SqliteConnectionStringBuilder
        {
            DataSource = file, Mode = mode, ForeignKeys = true, Pooling = false, DefaultTimeout = 5
        }.ToString()).Options);

    public static string CurrentMigration()
    {
        using var db = Connect(":memory:", SqliteOpenMode.Memory);
        return db.Database.GetMigrations().Last();
    }

    public static void Validate(LibraryPaths paths, IImageDecoder decoder, string migration)
    {
        bool pending;
        using (var db = Connect(paths.Database, SqliteOpenMode.ReadOnly))
        {
            var known = db.Database.GetMigrations().ToArray();
            var index = Array.IndexOf(known, migration);
            if (index < 0)
                throw new ValidationException("Versão do banco incompatível. Abra o backup em uma versão compatível do aplicativo.");

            db.Database.OpenConnection();
            db.Database.ExecuteSqlRaw("PRAGMA trusted_schema=OFF");
            // Comparar com o esquema produzido pela migração, mesmo se o histórico declarado for válido.
            using var reference = Connect(":memory:", SqliteOpenMode.Memory);
            reference.Database.OpenConnection();
            reference.GetService<IMigrator>().Migrate(migration);
            if (!Schema(db).SequenceEqual(Schema(reference)) ||
                !db.Database.GetAppliedMigrations().SequenceEqual(known.Take(index + 1)))
                throw new InvalidDataException();

            MigrationSnapshot.CheckIntegrity((SqliteConnection)db.Database.GetDbConnection());
            pending = index < known.Length - 1;
            if (!pending)
                CheckContent(db, paths, decoder);
        }

        if (pending)
        {
            using (var writable = Connect(paths.Database, SqliteOpenMode.ReadWrite))
                LibraryStorage.MigrateExisting(paths, writable);
            Validate(paths, decoder, CurrentMigration());
        }
    }

    private static IEnumerable<string> Schema(LibraryDbContext db)
    {
        using var query = db.Database.GetDbConnection().CreateCommand();
        query.CommandText = "SELECT sql FROM sqlite_schema WHERE sql IS NOT NULL AND name NOT GLOB 'sqlite_*' ORDER BY name";
        using var reader = query.ExecuteReader();
        while (reader.Read()) yield return reader.GetString(0);
    }

    private static void CheckContent(LibraryDbContext db, LibraryPaths paths, IImageDecoder decoder)
    {
        var files = Directory.EnumerateFiles(paths.Covers).Select(Path.GetFileName).ToHashSet();
        foreach (var group in db.Set<BookCover>().AsNoTracking().AsEnumerable().GroupBy(c => c.BookId))
        {
            if (group.Count(c => c.IsPrimary) != 1) throw new InvalidDataException();
            foreach (var cover in group)
            {
                var name = cover.RelativePath;
                if (!CoverFiles.IsManagedName(name) || !files.Remove(name)) throw new InvalidDataException();
                var path = Path.Combine(paths.Covers, name);
                CoverImage.CheckSize(new FileInfo(path).Length);
                if (CoverImage.Decode(File.ReadAllBytes(path), decoder).Extension != Path.GetExtension(name))
                    throw new InvalidDataException();
            }
        }
        if (files.Count != 0) throw new InvalidDataException();

        foreach (var book in db.Books.AsNoTracking())
        {
            var reading = book.Reading;
            if (reading.Validate(DateOnly.FromDateTime(DateTime.Today)) != reading)
                throw new InvalidDataException();
            book.Rename(book.Title);
            book.SetTexts(book.Synopsis, book.Review);
        }
        foreach (var rating in db.Set<BookRating>().AsNoTracking().Include(r => r.Scores))
        {
            if (rating.Mode == RatingMode.Direct && rating.Scores.Count != 0)
                throw new InvalidDataException();
            rating.ToValue();
        }
    }
}
