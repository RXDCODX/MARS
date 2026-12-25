using MARS.Discord.Infrastructure.Services.CommandMenu;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Discord.Tests.Services.CommandMenu;

public sealed class DiscordCommandMenuSyncHostedServiceTests
{
    [Fact]
    public async Task FailedPublicationIsRetriedAndSuccessfulMenuRefreshed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var time = new ManualTimerTimeProvider();
        var publisher = new FakePublisher(failures: 1);
        using var service = new DiscordCommandMenuSyncHostedService(
            publisher,
            NullLogger<DiscordCommandMenuSyncHostedService>.Instance,
            time
        );

        await service.StartAsync(cancellationToken);
        await WaitUntilAsync(() => publisher.Calls == 1, cancellationToken);
        await WaitUntilAsync(() => time.TimerCount > 0, cancellationToken);

        time.UtcNow = time.UtcNow.Add(TimeSpan.FromSeconds(29));
        await Task.Delay(20, cancellationToken);
        Assert.Equal(1, publisher.Calls);

        time.UtcNow = time.UtcNow.Add(TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => publisher.Calls == 2, cancellationToken);
        await WaitUntilAsync(() => time.TimerCount > 0, cancellationToken);

        time.UtcNow = time.UtcNow.Add(TimeSpan.FromHours(6));
        await WaitUntilAsync(() => publisher.Calls == 3, cancellationToken);

        await service.StopAsync(cancellationToken);
    }

    private static async Task WaitUntilAsync(
        Func<bool> condition,
        CancellationToken cancellationToken
    )
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Условие не наступило за отведённое время.");
            }

            await Task.Delay(10, cancellationToken);
        }
    }

    private sealed class FakePublisher(int failures) : IDiscordCommandMenuPublisher
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public Task PublishAsync(CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _calls);
            return call <= failures
                ? Task.FromException(new InvalidOperationException("Каталог Discord-команд пуст."))
                : Task.CompletedTask;
        }
    }
}
