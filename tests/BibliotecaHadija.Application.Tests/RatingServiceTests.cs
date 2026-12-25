using BibliotecaHadija.Application.Ratings;
using BibliotecaHadija.Domain.Entities;

namespace BibliotecaHadija.Application.Tests;

public sealed class RatingServiceTests
{
    [Fact]
    public async Task ChangesAndRemovalRespectConfirmation()
    {
        var repository = new TestRatings();
        var service = new RatingService(repository);
        await service.SaveAsync(1, RatingValue.Direct(0));
        Assert.False(repository.Confirmed);
        await service.SaveAsync(1, RatingValue.ByCriteria([new(1, 0)]), true);
        Assert.True(repository.Confirmed);
        await service.RemoveAsync(1, false);
        Assert.False(repository.Removed);
        await service.RemoveAsync(1, true);
        Assert.True(repository.Removed);
    }

    private sealed class TestRatings : IRatingRepository
    {
        public bool Confirmed { get; private set; }
        public bool Removed { get; private set; }

        public Task SaveAsync(long bookId, RatingValue value, bool modeChangeConfirmed, CancellationToken token)
        {
            Confirmed = modeChangeConfirmed;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(long bookId, CancellationToken token)
        {
            Removed = true;
            return Task.CompletedTask;
        }
    }
}
