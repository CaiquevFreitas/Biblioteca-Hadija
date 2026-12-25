using BibliotecaHadija.Domain.Entities;

namespace BibliotecaHadija.Application.Ratings;

public interface IRatingRepository
{
    Task SaveAsync(long bookId, RatingValue value, bool modeChangeConfirmed, CancellationToken token);
    Task RemoveAsync(long bookId, CancellationToken token);
}

public sealed class RatingService(IRatingRepository repository)
{
    public Task SaveAsync(long bookId, RatingValue value, bool modeChangeConfirmed = false,
        CancellationToken token = default) =>
        repository.SaveAsync(bookId, value, modeChangeConfirmed, token);

    public Task RemoveAsync(long bookId, bool confirmed, CancellationToken token = default) =>
        confirmed ? repository.RemoveAsync(bookId, token) : Task.CompletedTask;
}
