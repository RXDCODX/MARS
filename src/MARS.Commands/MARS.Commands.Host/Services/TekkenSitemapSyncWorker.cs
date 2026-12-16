using System.Diagnostics.CodeAnalysis;
using MARS.Commands.Application.Services.TekkenFrameData;
using Microsoft.Extensions.Options;

namespace MARS.Commands.Host.Services;

/// <summary>
/// Фоном обновляет только ростер персонажей из sitemap Okizeme. Мувлисты
/// догружаются лениво при обращении к персонажу.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class TekkenSitemapSyncWorker(
    ITekkenFrameDataService frameData,
    IOptions<TekkenFrameDataOptions> options,
    ILogger<TekkenSitemapSyncWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan delay;

            try
            {
                await frameData.RefreshRosterAsync(stoppingToken);
                delay = options.Value.SitemapRefreshInterval;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Не удалось обновить список персонажей Tekken 8 из Okizeme");
                delay = options.Value.RetryInterval;
            }

            if (delay <= TimeSpan.Zero)
            {
                delay = DefaultDelay;
            }

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
