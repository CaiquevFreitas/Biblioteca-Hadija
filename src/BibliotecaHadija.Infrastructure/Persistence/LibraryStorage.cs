using Microsoft.EntityFrameworkCore;
using BibliotecaHadija.Infrastructure.Files;
using BibliotecaHadija.Infrastructure.Backup;

namespace BibliotecaHadija.Infrastructure.Persistence;

public sealed class LibraryStorage(LibraryPaths paths, IDbContextFactory<LibraryDbContext> factory, CoverFiles files) : IDisposable
{
    private FileStream? _instanceLock;

    public Task InitializeAsync() => Task.Run(() =>
    {
        Directory.CreateDirectory(paths.Root);
        try
        {
            // O Windows libera a exclusividade também se o processo for interrompido.
            _instanceLock = new FileStream(Path.Combine(paths.Root, "library.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex) when ((ex.HResult & 0xffff) == 32)
        {
            throw new LibraryStartupException("A biblioteca já está aberta. Feche a outra janela e tente novamente.", ex);
        }

        Directory.CreateDirectory(paths.Maintenance);
        Recovered = RestoreSwitch.Recover(paths);
        Directory.CreateDirectory(paths.Data);
        Directory.CreateDirectory(paths.Covers);
        Directory.CreateDirectory(paths.Logs);

        using var db = factory.CreateDbContext();
        if (!File.Exists(paths.Database))
        {
            db.Database.Migrate();
            return;
        }

        var migrations = db.Database.GetMigrations().ToArray();
        var applied = db.Database.GetAppliedMigrations().ToArray();
        if (!applied.SequenceEqual(migrations.Take(applied.Length)))
            throw new LibraryStartupException("Esta base usa outra versão do aplicativo. Abra-a com uma versão compatível.");

        if (!db.Database.GetPendingMigrations().Any())
        {
            files.RetryCleanup(db);
            return;
        }

        MigrateExisting(paths, db);
    });

    public bool Recovered { get; private set; }

    internal static void MigrateExisting(LibraryPaths paths, LibraryDbContext db)
    {
        string snapshot;
        try
        {
            snapshot = MigrationSnapshot.Create(paths);
        }
        catch (Exception ex)
        {
            throw new LibraryStartupException(
                "Não foi possível verificar a cópia de segurança. A atualização não foi iniciada. Verifique o espaço em disco, as permissões e as capas.", ex);
        }

        try
        {
            db.Database.Migrate();
        }
        catch (Exception ex)
        {
            throw new LibraryStartupException(
                $"A atualização falhou. Preserve a cópia em maintenance\\{snapshot} e solicite ajuda para recuperar a biblioteca.", ex);
        }
    }

    public void Dispose() => _instanceLock?.Dispose();
}

public sealed class LibraryStartupException(string message, Exception? inner = null) : Exception(message, inner);
