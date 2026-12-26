namespace BibliotecaHadija.Application.Backup;

public interface IBackupStore
{
    Task<string> CreateAsync(string directory);
    Task<IPreparedRestore> PrepareAsync(string archive);
}

public interface IPreparedRestore : IAsyncDisposable
{
    DateTimeOffset CreatedAt { get; }
    Task ApplyAsync();
}

public sealed class BackupService(IBackupStore store)
{
    public Task<string> CreateAsync(string directory) => store.CreateAsync(directory);

    public async Task<bool> RestoreAsync(string archive, Func<DateTimeOffset, bool> confirm)
    {
        await using var prepared = await store.PrepareAsync(archive);
        if (!confirm(prepared.CreatedAt))
            return false;

        await prepared.ApplyAsync();
        return true;
    }
}

public sealed class RecoveryRequiredException(string message, Exception inner) : Exception(message, inner);
