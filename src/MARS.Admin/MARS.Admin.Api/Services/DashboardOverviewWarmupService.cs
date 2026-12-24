namespace MARS.Admin.Api.Services;

/// <summary>
/// Прогревает снимок обзора в фоне, чтобы первое открытие страницы не ждало
/// health-check'ов всех сервисов и запросов в Prometheus.
/// </summary>
public sealed class DashboardOverviewWarmupService(
    IDashboardOverviewService overviewService,
    ILogger<DashboardOverviewWarmupService> logger
) : BackgroundService
{
    // Интервал согласован с DashboardOverviewService.MaxSnapshotAge (30 s): чаще обновлять снимок всё равно некому, а каждый опрос — это /health всех сервисов.
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await overviewService.RefreshAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Не удалось прогреть обзор дашборда");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
