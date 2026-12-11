using MARS.Admin.Api.Contracts;
using MARS.Admin.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Admin.Tests.Services;

/// <summary>
/// Фоновый прогрев обзора: первое открытие страницы не должно ждать
/// health-check'ов и Prometheus, а сбой прогрева не останавливает цикл.
/// </summary>
public sealed class DashboardOverviewWarmupServiceTests
{
    [Fact]
    public async Task WarmupRefreshesSnapshotAndStopsCleanly()
    {
        var overview = new RecordingOverviewService();
        var service = new DashboardOverviewWarmupService(
            overview,
            NullLogger<DashboardOverviewWarmupService>.Instance
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        await service.StartAsync(cancellationToken);
        await overview.FirstRefresh.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

        try
        {
            Assert.True(overview.RefreshCalls >= 1);
        }
        finally
        {
            await service.StopAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task RefreshFailureDoesNotStopTheLoop()
    {
        var overview = new RecordingOverviewService { FailRefresh = true };
        var service = new DashboardOverviewWarmupService(
            overview,
            NullLogger<DashboardOverviewWarmupService>.Instance
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        await service.StartAsync(cancellationToken);
        await overview.FailedRefresh.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        await service.StopAsync(cancellationToken);

        Assert.True(overview.RefreshCalls >= 1);
    }

    private sealed class RecordingOverviewService : IDashboardOverviewService
    {
        private readonly TaskCompletionSource _firstRefresh = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private readonly TaskCompletionSource _failedRefresh = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        public bool FailRefresh { get; init; }

        public int RefreshCalls { get; private set; }

        public Task FirstRefresh => _firstRefresh.Task;

        public Task FailedRefresh => _failedRefresh.Task;

        public DashboardOverviewResponse? Current => null;

        public Task<DashboardOverviewResponse> GetSnapshotAsync(
            CancellationToken cancellationToken = default
        ) => RefreshAsync(cancellationToken);

        public Task<DashboardOverviewResponse> RefreshAsync(
            CancellationToken cancellationToken = default
        )
        {
            RefreshCalls++;

            if (FailRefresh)
            {
                _failedRefresh.TrySetResult();
                throw new InvalidOperationException("Prometheus недоступен");
            }

            _firstRefresh.TrySetResult();
            return Task.FromResult(new DashboardOverviewResponse());
        }
    }
}
