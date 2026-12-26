using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Infrastructure.Files;
using BibliotecaHadija.Infrastructure.Persistence;

namespace BibliotecaHadija.Infrastructure.Backup;

internal static class BackupPackage
{
    private const string Database = "data/biblioteca.db";
    private const string ManifestName = "manifest.json";
    private const int MaxFiles = 100_002;
    private const int MaxManifest = 16 * 1024 * 1024;
    private const long MaxDatabase = 2L << 30;
    private const long MaxTotal = 20L << 30;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false, PropertyNameCaseInsensitive = false, MaxDepth = 4
    };

    private sealed record Manifest(int FormatVersion, string AppVersion, string Migration,
        DateTimeOffset CreatedAtUtc, Dictionary<string, string> Files);

    internal static void CheckSpace(string path, long bytes)
    {
        var drive = new DriveInfo(Path.GetPathRoot(path)!);
        if (drive.AvailableFreeSpace < bytes)
            throw new ValidationException("Espaço insuficiente. Libere espaço na unidade da biblioteca e no destino e tente novamente.");
    }

    public static void Write(string snapshot, Stream output, string migration)
    {
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var files = new Dictionary<string, string>();
        void Add(string source, string name)
        {
            using var input = File.OpenRead(source);
            files.Add(name, Convert.ToHexString(SHA256.HashData(input)));
            input.Position = 0;
            using var entry = zip.CreateEntry(name, CompressionLevel.Fastest).Open();
            input.CopyTo(entry);
        }

        Add(Path.Combine(snapshot, "biblioteca.db"), Database);
        var covers = Path.Combine(snapshot, "covers");
        if (Directory.Exists(covers))
            foreach (var path in Directory.EnumerateFiles(covers))
                Add(path, "covers/" + Path.GetFileName(path));

        var manifest = new Manifest(1, typeof(BackupPackage).Assembly.GetName().Version!.ToString(),
            migration, DateTimeOffset.UtcNow, files);
        using var stream = zip.CreateEntry(ManifestName).Open();
        JsonSerializer.Serialize(stream, manifest, Json);
    }

    public static DateTimeOffset Extract(Stream input, LibraryPaths stage, IImageDecoder decoder)
    {
        using var zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName;
            if (!names.Add(name) || names.Count > MaxFiles || entry.Length <= 0 || entry.Length > MaxTotal - total)
                throw new InvalidDataException();
            total += entry.Length;
            switch (name)
            {
                case ManifestName when entry.Length <= MaxManifest:
                case Database when entry.Length <= MaxDatabase:
                    break;
                default:
                    if (!name.StartsWith("covers/", StringComparison.Ordinal) || !CoverFiles.IsManagedName(name[7..]))
                        throw new InvalidDataException();
                    CoverImage.CheckSize(entry.Length);
                    break;
            }
        }

        var metadata = zip.GetEntry(ManifestName) ?? throw new InvalidDataException();
        using var bytes = new MemoryStream();
        CopyExact(metadata, bytes);
        var manifest = JsonSerializer.Deserialize<Manifest>(bytes.ToArray(), Json) ?? throw new InvalidDataException();
        if (manifest.FormatVersion != 1 || !Version.TryParse(manifest.AppVersion, out _) ||
            manifest.CreatedAtUtc == default || manifest.CreatedAtUtc.Offset != TimeSpan.Zero ||
            string.IsNullOrWhiteSpace(manifest.Migration))
            throw new ValidationException("Versão de backup incompatível. Escolha um ZIP gerado por uma versão compatível.");
        if (manifest.Files is null || manifest.Files.Count != names.Count - 1 || zip.GetEntry(Database) is null)
            throw new InvalidDataException();

        CheckSpace(stage.Root, total);
        Directory.CreateDirectory(stage.Data);
        Directory.CreateDirectory(stage.Covers);
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName;
            if (name == ManifestName) continue;
            var target = name == Database ? stage.Database : Path.Combine(stage.Covers, name[7..]);
            using var file = new FileStream(target, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            CopyExact(entry, file);
            file.Flush(flushToDisk: true);
            file.Position = 0;
            if (!manifest.Files.TryGetValue(name, out var hash) ||
                !string.Equals(hash, Convert.ToHexString(SHA256.HashData(file)), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
        }

        BackupValidation.Validate(stage, decoder, manifest.Migration);
        return manifest.CreatedAtUtc;
    }

    private static void CopyExact(ZipArchiveEntry entry, Stream output)
    {
        using var input = entry.Open();
        var remaining = entry.Length;
        var buffer = new byte[81920];
        while (remaining > 0)
        {
            var read = input.Read(buffer, 0, (int)Math.Min(remaining, buffer.Length));
            if (read == 0) throw new InvalidDataException();
            output.Write(buffer, 0, read);
            remaining -= read;
        }
        if (input.ReadByte() != -1) throw new InvalidDataException();
    }
}
