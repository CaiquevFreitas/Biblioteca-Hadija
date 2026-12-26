using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace BibliotecaHadija.Infrastructure.Persistence;

internal static class MigrationSnapshot
{
    public static string Create(LibraryPaths paths, string? destination = null)
    {
        destination ??= paths.Maintenance;
        var name = $"migration-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";
        var staging = Path.Combine(destination, name + ".partial");
        Directory.CreateDirectory(staging);
        var database = Path.Combine(staging, "biblioteca.db");

        using (var source = Open(paths.Database, SqliteOpenMode.ReadOnly))
        using (var target = Open(database, SqliteOpenMode.ReadWriteCreate))
            source.BackupDatabase(target);

        using (var copy = Open(database, SqliteOpenMode.ReadOnly))
        {
            CheckIntegrity(copy);
            using var command = copy.CreateCommand();
            command.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name='BookCovers'";
            if (command.ExecuteScalar() is not null)
            {
                command.CommandText = "SELECT RelativePath FROM BookCovers";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    CopyCover(paths.Covers, staging, reader.GetString(0));
            }
        }

        // Apenas pastas com a cópia verificada recebem o nome definitivo.
        Directory.Move(staging, Path.Combine(destination, name));
        return name;
    }

    internal static void CheckIntegrity(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        if (command.ExecuteScalar() as string != "ok")
            throw new InvalidDataException();
        command.CommandText = "PRAGMA foreign_key_check";
        if (command.ExecuteScalar() is not null)
            throw new InvalidDataException();
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false, ForeignKeys = true
        }.ToString());
        connection.Open();
        return connection;
    }

    private static void CopyCover(string root, string staging, string relativePath)
    {
        var source = root;
        foreach (var part in relativePath.Split('/', '\\'))
        {
            if (part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || part.EndsWith(' ') || part.EndsWith('.'))
                throw new InvalidDataException();

            source = Path.Combine(source, part);
            if (File.GetAttributes(source).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException();
        }

        var destination = Path.Combine(staging, "covers", relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using var input = File.OpenRead(source);
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        input.CopyTo(output);
        output.Flush(flushToDisk: true);
        input.Position = output.Position = 0;
        if (!SHA256.HashData(input).SequenceEqual(SHA256.HashData(output)))
            throw new InvalidDataException();
    }
}
