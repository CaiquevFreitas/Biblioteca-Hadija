using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Backup;
using BibliotecaHadija.Infrastructure.Persistence;

namespace BibliotecaHadija.Infrastructure.Backup;

internal static class RestoreSwitch
{
    private const string Pending = "restore.pending";
    private const string RecoveryMessage =
        "Não foi possível concluir a recuperação. Feche e reabra a biblioteca. Se o problema continuar, preserve a pasta maintenance e solicite ajuda.";

    public static void Apply(LibraryPaths live, LibraryPaths stage, LibraryAccess access, Action verify)
    {
        var previous = new LibraryPaths(Path.Combine(live.Maintenance, Pending));
        if (Directory.Exists(previous.Root))
            throw new IOException();
        Directory.CreateDirectory(previous.Root);
        try
        {
            // Mover as pastas inteiras mantém o WAL e demais auxiliares junto com a base de origem.
            Directory.Move(live.Data, previous.Data);
            Directory.Move(live.Covers, previous.Covers);
            Directory.Move(stage.Data, live.Data);
            Directory.Move(stage.Covers, live.Covers);
            verify();
            Directory.Move(previous.Root, Path.Combine(live.Maintenance, $"previous-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}"));
        }
        catch (Exception failure)
        {
            try { Recover(live); }
            catch (Exception recovery)
            {
                access.Block();
                throw new RecoveryRequiredException(RecoveryMessage, new AggregateException(failure, recovery));
            }
            throw new ValidationException("A troca falhou. Verifique o espaço livre, feche arquivos em uso e tente novamente.", failure);
        }
    }

    public static bool Recover(LibraryPaths live)
    {
        var previous = new LibraryPaths(Path.Combine(live.Maintenance, Pending));
        if (!Directory.Exists(previous.Root)) return false;
        try
        {
            // Cada passo pode ser repetido, inclusive após uma interrupção da própria reversão.
            Revert(previous.Data, live.Data);
            Revert(previous.Covers, live.Covers);
            if (!File.Exists(live.Database) || !Directory.Exists(live.Covers))
                throw new InvalidDataException();
            Directory.Move(previous.Root, Path.Combine(live.Maintenance, $"interrupted-{Guid.NewGuid():N}"));
            return true;
        }
        catch (Exception ex)
        {
            throw new LibraryStartupException(RecoveryMessage, ex);
        }
    }

    private static void Revert(string original, string current)
    {
        if (!Directory.Exists(original)) return;
        if (Directory.Exists(current))
            Directory.Move(current, original + ".rejected");
        Directory.Move(original, current);
    }
}
