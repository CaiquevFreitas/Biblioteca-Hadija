using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using BibliotecaHadija.Application.Backup;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace BibliotecaHadija.Infrastructure.Backup;

internal sealed class BackupStore(LibraryPaths paths, LibraryAccess access, IImageDecoder decoder) : IBackupStore
{
    public Task<string> CreateAsync(string directory) => Task.Run(() =>
    {
        using var reservation = access.Enter(maintenance: true);
        using var work = new Workspace(paths);
        try
        {
            CheckLocal(directory);
            var snapshot = Snapshot(work);
            var size = new DirectoryInfo(snapshot).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
            BackupPackage.CheckSpace(directory, size);
            var name = $"biblioteca-backup-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.zip";
            var temporary = Path.Combine(directory, $".{Guid.NewGuid():N}.partial");
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    BackupPackage.Write(snapshot, file, BackupValidation.CurrentMigration());
                    file.Flush(flushToDisk: true);
                    file.Position = 0;
                    BackupPackage.Extract(file, work.Stage, decoder);
                }
                if (File.Exists(Path.Combine(directory, name)))
                    name = $"{Path.GetFileNameWithoutExtension(name)}-{Guid.NewGuid():N}.zip";
                File.Move(temporary, Path.Combine(directory, name));
                return name;
            }
            finally
            {
                try { File.Delete(temporary); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
        catch (Exception ex) { throw Explain(ex, creating: true); }
    });

    public Task<IPreparedRestore> PrepareAsync(string archive) => Task.Run<IPreparedRestore>(() =>
    {
        var reservation = access.Enter(maintenance: true);
        var work = new Workspace(paths);
        try
        {
            CheckLocal(archive);
            using var input = File.OpenRead(archive);
            var created = BackupPackage.Extract(input, work.Stage, decoder);
            return new PreparedRestore(created, reservation, work, () =>
            {
                try
                {
                    Snapshot(work);
                    RestoreSwitch.Apply(paths, work.Stage, access,
                        () => BackupValidation.Validate(paths, decoder, BackupValidation.CurrentMigration()));
                }
                catch (RecoveryRequiredException)
                {
                    work.Preserve = true;
                    throw;
                }
                catch (Exception ex) { throw Explain(ex, creating: false); }
            });
        }
        catch (Exception ex)
        {
            work.Dispose();
            reservation.Dispose();
            throw Explain(ex, creating: false);
        }
    });

    private string Snapshot(Workspace work)
    {
        BackupPackage.CheckSpace(paths.Root, new FileInfo(paths.Database).Length);
        return Path.Combine(work.Root, MigrationSnapshot.Create(paths, work.Root));
    }

    private void CheckLocal(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") ||
            new DriveInfo(Path.GetPathRoot(path)!).DriveType == DriveType.Network)
            throw new ValidationException("Selecione uma unidade local para o backup.");
        var full = Path.GetFullPath(path);
        foreach (var folder in new[] { paths.Data, paths.Covers, paths.Maintenance })
        {
            var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            if ((full + Path.DirectorySeparatorChar).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("Escolha um local fora das pastas de dados da biblioteca.");
        }
    }

    private static ValidationException Explain(Exception ex, bool creating)
    {
        var prefix = creating ? "Backup não criado. " : "Acervo anterior preservado. ";
        var reason = ex switch
        {
            ValidationException => ex.Message,
            SqliteException { SqliteErrorCode: 13 } => "Libere espaço em disco e tente novamente.",
            IOException io when (io.HResult & 0xffff) is 39 or 112 => "Libere espaço em disco e tente novamente.",
            LibraryStartupException => "Não foi possível atualizar a cópia do banco. Confira o espaço livre e a versão do aplicativo.",
            InvalidDataException or JsonException or SqliteException or FormatException or InvalidOperationException
                or NotSupportedException or OverflowException => creating
                    ? "Confira a integridade do banco e das capas antes de tentar novamente."
                    : "O backup está incompleto, corrompido ou incompatível. Escolha outro arquivo ZIP.",
            _ => "Verifique o espaço livre, os arquivos de capa e as permissões de acesso ao disco."
        };
        return new ValidationException(prefix + reason, ex);
    }

    private sealed class Workspace(LibraryPaths paths) : IDisposable
    {
        public string Root { get; } = Path.Combine(paths.Maintenance, $"backup-{Guid.NewGuid():N}.partial");
        public LibraryPaths Stage => new(Path.Combine(Root, "stage"));
        public bool Preserve { get; set; }

        public void Dispose()
        {
            if (Preserve || !Directory.Exists(Root)) return;
            try { Directory.Delete(Root, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private sealed class PreparedRestore(DateTimeOffset created, IDisposable reservation, Workspace work, Action apply)
        : IPreparedRestore
    {
        public DateTimeOffset CreatedAt => created;
        private int _used;

        public Task ApplyAsync()
        {
            if (Interlocked.Exchange(ref _used, 1) != 0)
                throw new InvalidOperationException("A preparação da restauração já foi encerrada.");
            return Task.Run(apply);
        }

        public async ValueTask DisposeAsync()
        {
            Interlocked.Exchange(ref _used, 1);
            try { await Task.Run(work.Dispose); }
            finally { reservation.Dispose(); }
        }
    }
}
