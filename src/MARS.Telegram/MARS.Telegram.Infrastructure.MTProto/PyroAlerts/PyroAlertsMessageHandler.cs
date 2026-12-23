using System.Globalization;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.PyroAlerts;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Принимает медиа из секретного донатного чата и из лички участников.
/// </summary>
/// <remarks>
/// Членство в чате и есть разрешение: Telegram не даст написать в чат тому, кого
/// там нет. Для лички проверяется сохранённый эффективный доступ — ручная выдача
/// или текущее членство.
/// </remarks>
public sealed class PyroAlertsMessageHandler(
    IOptionsMonitor<TelegramConfiguration> options,
    PyroAlertsMediaFactory mediaFactory,
    PyroAlertsAccessService accessService,
    PyroAlertsRateLimiter rateLimiter,
    PyroAlertsChatState chatState,
    IPyroAlertPublisher publisher,
    IBusinessActivityLogger activityLogger,
    ILogger<PyroAlertsMessageHandler> logger
) : ITelegramIncomingHandler
{
    private const string DmRefusalText =
        "Доступ к PyroAlerts есть только у участников донатного чата.";

    public async Task HandleAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        CancellationToken cancellationToken
    )
    {
        var configuration = options.CurrentValue;
        if (configuration.PyroAlertsChatId is not { } configuredChatId)
        {
            return;
        }

        if (message.SenderUserId is not { } senderId || !message.HasMedia)
        {
            return;
        }

        var source = ResolveSource(configuredChatId, message);
        if (source is null)
        {
            return;
        }

        if (await chatState.IsStoppedAsync(cancellationToken))
        {
            return;
        }

        if (
            source == PyroAlertSource.DirectMessage
            && !await accessService.HasDirectAccessAsync(senderId, cancellationToken)
        )
        {
            await RefuseAsync(client, message, senderId, cancellationToken);
            return;
        }

        if (!mediaFactory.TryGetSize(message, out var size))
        {
            return;
        }

        var maxBytes = (long)Math.Max(0, configuration.PyroAlertsMaxFileMb) * 1024 * 1024;
        if (maxBytes > 0 && size > maxBytes)
        {
            Reject(senderId, "file-too-large", size);
            return;
        }

        if (!rateLimiter.TryAcquire(senderId, out var rateReason))
        {
            Reject(senderId, "rate-limit:" + rateReason, size);
            return;
        }

        var profile = await client.GetUserAsync(senderId, cancellationToken);
        if (profile is { IsBot: true })
        {
            return;
        }

        var senderName =
            profile?.DisplayName
            ?? await accessService.GetNameAsync(senderId, cancellationToken)
            ?? senderId.ToString(CultureInfo.InvariantCulture);

        var media = await mediaFactory.BuildAsync(
            client,
            message,
            senderId,
            senderName,
            cancellationToken
        );
        if (media is null)
        {
            return;
        }

        await publisher.PublishAsync(
            new PyroAlertRequested
            {
                Media = media,
                SenderUserId = senderId,
                SenderName = senderName,
                Source = source.Value,
            },
            cancellationToken
        );

        if (source == PyroAlertSource.Chat)
        {
            await accessService.ApplyMembershipAsync(
                senderId,
                senderName,
                isMember: true,
                cancellationToken
            );
            await ReactAsync(client, message, cancellationToken);
        }

        activityLogger.Log(
            new BusinessActivity
            {
                Category = "pyro-alerts",
                Action = "alert-accepted",
                Summary = "Алерт из Telegram принят",
                ActorType = "user",
                ActorId = senderId.ToString(CultureInfo.InvariantCulture),
                ActorDisplayName = senderName,
                Platform = "telegram",
                SubjectType = "pyro-alert",
                Metadata = new Dictionary<string, string?>
                {
                    ["source"] = source == PyroAlertSource.Chat ? "chat" : "dm",
                    ["sizeBytes"] = size.ToString(CultureInfo.InvariantCulture),
                },
            }
        );
    }

    private static PyroAlertSource? ResolveSource(
        long configuredChatId,
        TelegramIncomingMessage message
    )
    {
        if (PyroAlertsChatId.ToNative(configuredChatId) == message.ChatId)
        {
            return PyroAlertSource.Chat;
        }

        if (message.SenderUserId is { } senderId && message.ChatId == senderId)
        {
            return PyroAlertSource.DirectMessage;
        }

        return null;
    }

    private async Task RefuseAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        long senderId,
        CancellationToken cancellationToken
    )
    {
        if (!rateLimiter.ShouldSendRefusal(senderId))
        {
            return;
        }

        try
        {
            await client.SendTextAsync(message.Peer, DmRefusalText, null, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogDebug(
                exception,
                "PyroAlerts: не удалось отправить отказ пользователю {UserId}",
                senderId
            );
        }

        Reject(senderId, "no-access", size: null);
    }

    private async Task ReactAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await client.SendReactionAsync(message.Peer, message.MessageId, "✅", cancellationToken);
        }
        catch (Exception exception)
        {
            // Реакция — подтверждение, а не часть доставки: без прав на неё
            // алерт всё равно уже ушёл в оверлей.
            logger.LogDebug(exception, "PyroAlerts: не удалось поставить реакцию");
        }
    }

    private void Reject(long senderId, string reason, long? size)
    {
        activityLogger.Log(
            new BusinessActivity
            {
                Category = "pyro-alerts",
                Action = "alert-rejected",
                Summary = "Алерт из Telegram отклонён",
                Outcome = BusinessActivityOutcome.Rejected,
                ActorType = "user",
                ActorId = senderId.ToString(CultureInfo.InvariantCulture),
                Platform = "telegram",
                SubjectType = "pyro-alert",
                Metadata = new Dictionary<string, string?>
                {
                    ["reason"] = reason,
                    ["sizeBytes"] = size?.ToString(CultureInfo.InvariantCulture),
                },
            }
        );
    }
}
