using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.ServerStats;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Фоновый прогрев статистики: панель не должна ждать health-check'ов при
/// открытии, а остановка хоста обязана завершать цикл без исключения.
/// </summary>
public sealed class ServerStatsWarmupServiceTests
{
    [Fact]
    public async Task WarmupRefreshesSnapshotAndStopsCleanly()
    {
        var snapshot = new RecordingSnapshotService();
        var service = new ServerStatsWarmupService(
            snapshot,
            NullLogger<ServerStatsWarmupService>.Instance
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        await service.StartAsync(cancellationToken);
        await snapshot.FirstRefresh.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

        try
        {
            Assert.True(snapshot.Calls >= 1);
        }
        finally
        {
            await service.StopAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task RefreshFailureDoesNotStopTheLoop()
    {
        var snapshot = new RecordingSnapshotService { FailFirstRefresh = true };
        var service = new ServerStatsWarmupService(
            snapshot,
            NullLogger<ServerStatsWarmupService>.Instance
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        await service.StartAsync(cancellationToken);
        await snapshot.FailedRefresh.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        await service.StopAsync(cancellationToken);

        Assert.True(snapshot.Calls >= 1);
    }

    private sealed class RecordingSnapshotService : IServerStatsSnapshotService
    {
        private readonly TaskCompletionSource _firstRefresh = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private readonly TaskCompletionSource _failedRefresh = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        public bool FailFirstRefresh { get; init; }

        public int Calls { get; private set; }

        public Task FirstRefresh => _firstRefresh.Task;

        public Task FailedRefresh => _failedRefresh.Task;

        public ServerStatsResponse? Current => null;

        public Task<ServerStatsResponse> GetSnapshotAsync(
            CancellationToken cancellationToken = default
        ) => RefreshAsync(cancellationToken);

        public Task<ServerStatsResponse> RefreshAsync(CancellationToken cancellationToken = default)
        {
            Calls++;

            if (FailFirstRefresh)
            {
                _failedRefresh.TrySetResult();
                throw new InvalidOperationException("health-check недоступен");
            }

            _firstRefresh.TrySetResult();
            return Task.FromResult(new ServerStatsResponse());
        }
    }
}
