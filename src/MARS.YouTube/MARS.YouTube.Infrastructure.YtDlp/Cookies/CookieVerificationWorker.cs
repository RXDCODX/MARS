using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp.Cookies;

/// <summary>
/// Периодическая строгая проверка управляемых cookies без удаления и отключения.
/// </summary>
public sealed class CookieVerificationWorker(
    IManagedCookiesService cookies,
    IManagedCookieRuntime runtime,
    IOptions<YouTubeOptions> options,
    ILogger<CookieVerificationWorker> logger
) : BackgroundService
{
    private readonly YouTubeOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_options.CookieVerificationInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }

            await RunCycleAsync(stoppingToken);
        }
    }

    public async Task RunCycleAsync(CancellationToken cancellationToken)
    {
        var snapshot = runtime.GetSnapshot();
        var providers = snapshot
            .Providers.Where(item => item.HasManagedJar)
            .Select(item => item.Provider)
            .ToList();

        foreach (var provider in providers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var result = await cookies.VerifyScheduledAsync(
                    CookieProviderIds.ToSlug(provider),
                    cancellationToken
                );

                if (result.Outcome == "storage-unavailable")
                {
                    logger.LogWarning(
                        "Плановая проверка cookies {Provider} не выполнена: хранилище недоступно.",
                        CookieProviderIds.ToSlug(provider)
                    );
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Плановая проверка cookies {Provider} завершилась ошибкой.",
                    CookieProviderIds.ToSlug(provider)
                );
            }
        }
    }
}
