using System.ComponentModel.DataAnnotations;

namespace BibliotecaHadija.Infrastructure.Persistence;

// A reserva pode ser liberada por outra thread depois de um await.
public sealed class LibraryAccess
{
    private readonly Lock _sync = new();
    private int _contexts;
    private bool _maintenance;
    private bool _blocked;

    internal IDisposable Enter(bool maintenance = false)
    {
        lock (_sync)
        {
            if (_blocked || _maintenance || maintenance && _contexts != 0)
                throw new ValidationException("A biblioteca está em uso. Aguarde a conclusão da operação e tente novamente.");

            _maintenance = maintenance;
            _contexts++;
            return new Lease(this);
        }
    }

    internal void Block()
    {
        lock (_sync)
            _blocked = true;
    }

    private sealed class Lease(LibraryAccess owner) : IDisposable
    {
        private bool _released;

        public void Dispose()
        {
            lock (owner._sync)
            {
                if (_released) return;
                _released = true;
                owner._contexts--;
                owner._maintenance = false;
            }
        }
    }
}
