namespace MARS.Twitch.Infrastructure.Services.ServerStats;

/// <summary>
/// Прогревает снимок статистики в фоне, чтобы открытие панели не ждало
/// health-check'ов AudioController, TTS и Discord.
/// </summary>
public sealed class ServerStatsWarmupService(
    IServerStatsSnapshotService snapshotService,
    ILogger<ServerStatsWarmupService> logger
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await snapshotService.RefreshAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Не удалось прогреть статистику сервера");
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
