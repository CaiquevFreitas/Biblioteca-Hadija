using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaHadija.Infrastructure.Files;

public sealed class CoverFiles(LibraryPaths paths) : ICoverFiles
{
    public Task<byte[]> ReadSourceAsync(string path, CancellationToken token) =>
        Task.Run(async () =>
        {
            if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") ||
                new DriveInfo(Path.GetPathRoot(path)!).DriveType == DriveType.Network)
                throw new ValidationException("Escolha um arquivo em uma unidade local.");

            await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            CoverImage.CheckSize(file.Length);
            var bytes = new byte[(int)file.Length];
            await file.ReadExactlyAsync(bytes, token);
            return bytes;
        }, token);

    public Task<byte[]> ReadManagedAsync(string relativePath, CancellationToken token) =>
        ReadSourceAsync(Resolve(relativePath), token);

    internal static bool IsManagedName(string name) =>
        name.Length == 36 && Guid.TryParseExact(name[..32], "N", out _) && name[32..] is ".jpg" or ".png";

    private string Resolve(string name)
    {
        if (!IsManagedName(name))
            throw new ValidationException("Referência de capa inválida. Importe a imagem novamente.");
        return Path.Combine(paths.Covers, name);
    }

    private string Marker(string name) => Path.Combine(paths.Maintenance, name + ".cleanup");

    internal async Task<string> StoreAsync(CoverImage image, List<string> pending, CancellationToken token)
    {
        var name = Guid.NewGuid().ToString("N") + image.Extension;
        await using var output = new FileStream(Resolve(name), FileMode.CreateNew, FileAccess.Write,
            FileShare.None, 81920, FileOptions.Asynchronous);
        pending.Add(name);
        File.WriteAllText(Marker(name), string.Empty);
        using var input = image.Open();
        await input.CopyToAsync(output, token);
        return name;
    }

    // Registrar antes do commit permite repetir a limpeza se um arquivo estiver em uso.
    internal void ScheduleRemoval(IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            try
            {
                Resolve(name);
                File.WriteAllText(Marker(name), string.Empty);
            }
            catch (ValidationException)
            {
                // Uma referência desconhecida nunca autoriza apagar um arquivo.
            }
        }
    }

    internal void Clean(LibraryDbContext db, IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            try
            {
                var file = Resolve(name);
                if (!db.Set<BookCover>().Any(c => EF.Functions.Collate(c.RelativePath, "NOCASE") == name))
                    File.Delete(file);
                File.Delete(Marker(name));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ValidationException
                or Microsoft.Data.Sqlite.SqliteException)
            {
                // Manter o marcador até ser possível verificar os vínculos e remover o arquivo.
            }
        }
    }

    internal void RetryCleanup(LibraryDbContext db) =>
        Clean(db, Directory.EnumerateFiles(paths.Maintenance, "*.cleanup").Select(p => Path.GetFileNameWithoutExtension(p)));
}
