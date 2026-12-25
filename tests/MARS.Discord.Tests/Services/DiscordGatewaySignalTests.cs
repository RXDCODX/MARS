using MARS.Discord.Infrastructure.Services.Gateway;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Версионный сигнал не теряет событие между проверкой условия и ожиданием:
/// ожидание со старой версией завершается сразу после Signal.
/// </summary>
public class DiscordGatewaySignalTests
{
    [Fact]
    public async Task SignalBeforeWaitWithOldVersionCompletesImmediately()
    {
        var signal = new DiscordGatewaySignal();
        var observedVersion = signal.Version;

        signal.Signal();

        await signal
            .WaitAsync(
                observedVersion,
                TimeSpan.FromMinutes(1),
                TimeProvider.System,
                TestContext.Current.CancellationToken
            )
            .WaitAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

        Assert.Equal(observedVersion + 1, signal.Version);
    }

    [Fact]
    public async Task SignalAfterWaitStartedCompletesWait()
    {
        var signal = new DiscordGatewaySignal();
        var observedVersion = signal.Version;
        var waitTask = signal.WaitAsync(
            observedVersion,
            TimeSpan.FromMinutes(1),
            TimeProvider.System,
            TestContext.Current.CancellationToken
        );

        Assert.False(waitTask.IsCompleted);
        signal.Signal();

        await waitTask.WaitAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.Equal(observedVersion + 1, signal.Version);
    }

    [Fact]
    public async Task WaitWithCurrentVersionTimesOut()
    {
        var signal = new DiscordGatewaySignal();

        await signal.WaitAsync(
            signal.Version,
            TimeSpan.FromMilliseconds(20),
            TimeProvider.System,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(0, signal.Version);
    }
}
