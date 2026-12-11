using MARS.MediaStorage.Host.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.MediaStorage.Tests.Services;

/// <summary>
/// Фоновая очистка memory-хранилища: файл, который никто не запросил, обязан
/// исчезнуть по жёсткому пределу, а остановка хоста — корректно завершить цикл.
/// Хранилище статическое, поэтому тест идёт в одной коллекции с остальными его
/// проверками.
/// </summary>
[Collection("MemoryStorage")]
public sealed class MemoryFileSweeperTests : IDisposable
{
    public void Dispose()
    {
        MemoryStorage.ClearStorage();
        MemoryStorage.Clock = TimeProvider.System;
    }

    [Fact]
    public async Task ExpiredFileIsSweptAndLoopStopsCleanly()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        MemoryStorage.Clock = clock;
        var cancellationToken = TestContext.Current.CancellationToken;

        await MemoryStorage.AddFileAsync("/alerts/stale.png", [1, 2, 3]);
        Assert.True(MemoryStorage.FileExists("/alerts/stale.png"));

        var sweeper = new MemoryFileSweeper(
            Options.Create(
                new MediaStorageOptions
                {
                    MemoryCleanupIntervalSeconds = 1,
                    MemoryFileTtlSeconds = 1,
                    MemoryFileMaxAgeMinutes = 1,
                }
            ),
            clock,
            NullLogger<MemoryFileSweeper>.Instance
        );

        await sweeper.StartAsync(cancellationToken);

        // Файл старше жёсткого предела: первый же проход обязан его убрать.
        clock.Advance(TimeSpan.FromMinutes(2));

        try
        {
            await WaitUntilAsync(() => !MemoryStorage.FileExists("/alerts/stale.png"));
        }
        finally
        {
            await sweeper.StopAsync(cancellationToken);
        }

        Assert.Equal(0, MemoryStorage.FileCount);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Memory-хранилище не очистилось.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }
}
