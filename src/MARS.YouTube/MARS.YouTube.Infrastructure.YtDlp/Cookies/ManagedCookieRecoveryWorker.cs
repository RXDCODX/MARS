using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp.Cookies;

/// <summary>
/// Асинхронно применяет миграции БД cookies и загружает/пересобирает активный
/// файл. Недоступность БД не блокирует старт сервиса: сервис работает на env
/// fallback и повторяет попытки с ограниченной паузой.
/// </summary>
public sealed class ManagedCookieRecoveryWorker(
    IManagedCookieRuntime runtime,
    IOptions<YouTubeOptions> options,
    ILogger<ManagedCookieRecoveryWorker> logger
) : BackgroundService
{
    private readonly YouTubeOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var firstFailure = true;

        while (!stoppingToken.IsCancellationRequested)
        {
            var refreshed = await RefreshOnceAsync(stoppingToken);

            if (!refreshed)
            {
                if (firstFailure)
                {
                    logger.LogWarning(
                        "Хранилище управляемых cookies недоступно; сервис продолжает работу без них и повторит загрузку автоматически."
                    );
                    firstFailure = false;
                }
                else
                {
                    logger.LogDebug("Повторная попытка загрузить управляемые cookies не удалась.");
                }
            }
            else
            {
                firstFailure = true;
            }

            var delay = refreshed
                ? _options.CookieStorageRefreshInterval
                : _options.CookieStorageRetryInterval;

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    internal async Task<bool> RefreshOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await runtime.RefreshAsync(cancellationToken);

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            runtime.MarkDatabaseUnavailable();
            logger.LogDebug(exception, "Не удалось загрузить управляемые cookies из хранилища.");

            return false;
        }
    }
}
