using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Запоминает canary-цели только при активных cookies провайдера; ошибки
/// хранилища логируются и не ломают основной вызов yt-dlp.
/// </summary>
public sealed class CookieProbeTargetRecorder(
    ICookieProbeTargetStore store,
    IManagedCookieRuntime runtime,
    TimeProvider timeProvider,
    ILogger<CookieProbeTargetRecorder> logger
) : ICookieProbeTargetRecorder
{
    private const int MaxTargetLength = 1024;

    public async Task RecordFailureAsync(
        CookieProvider provider,
        string? target,
        CancellationToken cancellationToken
    )
    {
        var normalized = target?.Trim();

        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > MaxTargetLength)
        {
            return;
        }

        if (!runtime.GetSnapshot().HasActiveCookies(provider))
        {
            logger.LogDebug(
                "Canary-цель cookies {Provider} не запоминается: cookies не настроены или неактивны.",
                CookieProviderIds.ToSlug(provider)
            );
            return;
        }

        try
        {
            await store.RecordFailureAsync(
                provider,
                normalized,
                timeProvider.GetUtcNow(),
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось запомнить canary-цель cookies для {Provider}.",
                CookieProviderIds.ToSlug(provider)
            );
        }
    }
}
