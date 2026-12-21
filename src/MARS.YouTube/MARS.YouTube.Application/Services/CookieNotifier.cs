using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Уведомляет Telegram только когда у провайдера есть активные cookies, а
/// реальное получение трека упало из-за авторизации или preview-потока.
/// </summary>
public sealed class CookieNotifier(
    ICookieNotificationSender sender,
    IOptions<CookieNotificationOptions> options,
    ICookieEventRecorder events,
    IManagedCookieRuntime runtime,
    TimeProvider timeProvider,
    ILogger<CookieNotifier> logger
) : ICookieNotifier
{
    private static readonly TimeSpan Cooldown = TimeSpan.FromHours(12);

    private readonly Lock _gate = new();
    private readonly Dictionary<CookieProvider, ProviderState> _states = [];
    private readonly long[] _chatIds = options.Value.LogChatIds ?? [];

    public Task HandleOutcomeAsync(
        CookieProvider provider,
        string outcome,
        string? message,
        CancellationToken cancellationToken
    )
    {
        if (outcome is not "verified" and not "saved")
        {
            return Task.CompletedTask;
        }

        lock (_gate)
        {
            GetState(provider).LastNotifiedUtc = null;
        }

        return Task.CompletedTask;
    }

    public async Task NotifyTrackFailureAsync(
        CookieProvider provider,
        string? detail,
        CancellationToken cancellationToken
    )
    {
        var providerSlug = CookieProviderIds.ToSlug(provider);

        if (!HasActiveCookies(provider))
        {
            logger.LogDebug(
                "Уведомление Telegram по cookies {Provider} не требуется: cookies не настроены или неактивны.",
                providerSlug
            );
            return;
        }

        var cooldownSkipped = false;

        lock (_gate)
        {
            var state = GetState(provider);
            var now = timeProvider.GetUtcNow();

            if (state.LastNotifiedUtc is not null && now - state.LastNotifiedUtc.Value < Cooldown)
            {
                cooldownSkipped = true;
            }
            else
            {
                state.LastNotifiedUtc = now;
            }
        }

        if (cooldownSkipped)
        {
            logger.LogDebug(
                "Уведомление Telegram по cookies {Provider} пропущено: cooldown 12 часов.",
                providerSlug
            );
            await RecordEventAsync(
                providerSlug,
                "skipped",
                "info",
                "Уведомление пропущено: cooldown 12 часов.",
                cancellationToken
            );
            return;
        }

        if (_chatIds.Length == 0)
        {
            logger.LogDebug(
                "Уведомления по cookies {Provider} отключены: Telegram:LogChatIds не задан.",
                providerSlug
            );
            await RecordEventAsync(
                providerSlug,
                "skipped",
                "info",
                "Уведомление не отправлено: Telegram:LogChatIds не задан.",
                cancellationToken
            );
            return;
        }

        var text = CookieNotificationMessages.Build(
            CookieProviderIds.ToDisplayName(provider),
            "track-failed",
            detail
        );

        try
        {
            var delivered = await sender.SendAsync(_chatIds, text, cancellationToken);

            if (delivered)
            {
                logger.LogInformation(
                    "Уведомление Telegram по cookies {Provider} отправлено (track-failed).",
                    providerSlug
                );
                await RecordEventAsync(
                    providerSlug,
                    "sent",
                    "info",
                    "Уведомление отправлено: track-failed.",
                    cancellationToken
                );
            }
            else
            {
                logger.LogWarning(
                    "Уведомление Telegram по cookies {Provider} не доставлено (track-failed).",
                    providerSlug
                );
                await RecordEventAsync(
                    providerSlug,
                    "failed",
                    "warning",
                    "Уведомление не доставлено: track-failed.",
                    cancellationToken
                );
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Ошибка отправки уведомления Telegram по cookies {Provider}.",
                providerSlug
            );
            await RecordEventAsync(
                providerSlug,
                "failed",
                "warning",
                "Ошибка отправки уведомления: track-failed.",
                cancellationToken
            );
        }
    }

    private bool HasActiveCookies(CookieProvider provider)
    {
        var snapshot = runtime.GetSnapshot();

        if (snapshot.HasManagedRows)
        {
            return snapshot.ActiveFileReady
                && snapshot.Providers.Any(item =>
                    item.Provider == provider && item.HasManagedJar && item.IsDecryptable
                );
        }

        return snapshot.EnvironmentFallbackConfigured;
    }

    private ProviderState GetState(CookieProvider provider)
    {
        if (!_states.TryGetValue(provider, out var state))
        {
            state = new ProviderState();
            _states[provider] = state;
        }

        return state;
    }

    private async Task RecordEventAsync(
        string providerSlug,
        string outcome,
        string level,
        string message,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await events.RecordAsync(
                new CookieEventEntry(
                    timeProvider.GetUtcNow(),
                    providerSlug,
                    "telegram",
                    "notify",
                    outcome,
                    level,
                    CookieNotificationMessages.Sanitize(message),
                    null,
                    null
                ),
                cancellationToken
            );
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось записать событие уведомления cookies {Provider}.",
                providerSlug
            );
        }
    }

    private sealed class ProviderState
    {
        public DateTimeOffset? LastNotifiedUtc { get; set; }
    }
}
