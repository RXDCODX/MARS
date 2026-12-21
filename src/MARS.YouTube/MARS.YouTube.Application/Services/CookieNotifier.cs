using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Уведомления Telegram о rejected/verification-unavailable с cooldown 12 часов
/// и порогом 3 последовательных недоступных проверок.
/// </summary>
public sealed class CookieNotifier(
    ICookieNotificationSender sender,
    IOptions<CookieNotificationOptions> options,
    ICookieEventRecorder events,
    TimeProvider timeProvider,
    ILogger<CookieNotifier> logger
) : ICookieNotifier
{
    private static readonly TimeSpan Cooldown = TimeSpan.FromHours(12);

    private readonly Lock _gate = new();
    private readonly Dictionary<CookieProvider, ProviderState> _states = [];
    private readonly long[] _chatIds = options.Value.LogChatIds ?? [];

    public async Task HandleOutcomeAsync(
        CookieProvider provider,
        string outcome,
        string? message,
        CancellationToken cancellationToken
    )
    {
        string? notificationReason;
        var cooldownSkipped = false;

        lock (_gate)
        {
            var state = GetState(provider);

            if (outcome is "verified" or "saved")
            {
                state.UnavailableCount = 0;
                state.LastNotifiedUtc = null;
                return;
            }

            if (outcome == "rejected")
            {
                state.UnavailableCount = 0;
                notificationReason = "rejected";
            }
            else if (outcome == "verification-unavailable")
            {
                state.UnavailableCount++;

                if (state.UnavailableCount < 3)
                {
                    return;
                }

                notificationReason = "verification-unavailable";
            }
            else
            {
                return;
            }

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

        var providerSlug = CookieProviderIds.ToSlug(provider);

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
            notificationReason!,
            message
        );

        try
        {
            var delivered = await sender.SendAsync(_chatIds, text, cancellationToken);

            if (delivered)
            {
                if (notificationReason == "verification-unavailable")
                {
                    lock (_gate)
                    {
                        GetState(provider).UnavailableCount = 0;
                    }
                }

                logger.LogInformation(
                    "Уведомление Telegram по cookies {Provider} отправлено ({Outcome}).",
                    providerSlug,
                    notificationReason
                );
                await RecordEventAsync(
                    providerSlug,
                    "sent",
                    "info",
                    $"Уведомление отправлено: {notificationReason}.",
                    cancellationToken
                );
            }
            else
            {
                logger.LogWarning(
                    "Уведомление Telegram по cookies {Provider} не доставлено ({Outcome}).",
                    providerSlug,
                    notificationReason
                );
                await RecordEventAsync(
                    providerSlug,
                    "failed",
                    "warning",
                    $"Уведомление не доставлено: {notificationReason}.",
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
                $"Ошибка отправки уведомления: {notificationReason}.",
                cancellationToken
            );
        }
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
        public int UnavailableCount { get; set; }

        public DateTimeOffset? LastNotifiedUtc { get; set; }
    }
}
