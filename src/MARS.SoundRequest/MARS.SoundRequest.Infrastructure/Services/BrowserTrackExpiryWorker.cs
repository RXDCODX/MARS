using MARS.Shared.Constants.SoundRequest;
using Microsoft.Extensions.Hosting;

namespace MARS.SoundRequest.Infrastructure.Services;

/// <summary>
/// Периодически убирает истёкший браузерный трек и уведомляет клиентов.
/// </summary>
public sealed class BrowserTrackExpiryWorker(
    BrowserTrackStateService browserTracks,
    TimeProvider timeProvider,
    ILogger<BrowserTrackExpiryWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(
                    TimeSpan.FromMilliseconds(BrowserTrackConstants.SweepIntervalMilliseconds),
                    timeProvider,
                    stoppingToken
                );

                try
                {
                    await browserTracks.ExpireIfNeededAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Не удалось убрать истёкший браузерный трек");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка хоста.
        }
    }
}
