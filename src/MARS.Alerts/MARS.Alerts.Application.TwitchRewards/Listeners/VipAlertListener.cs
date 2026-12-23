using System.Text.Json;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using Microsoft.AspNetCore.SignalR;

namespace MARS.Alerts.Application.TwitchRewards.Listeners;

/// <summary>
/// Показывает оверлей VipAlert, когда на канале выдают VIP.
/// </summary>
public sealed class VipAlertListener(
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    ILogger<VipAlertListener> logger
) : MarsEventListener<EventSubRawEvent>
{
    private const string VipGrantSubscription = "channel.vip.add";
    private const string NotificationMessageType = "notification";

    protected override async Task HandleCore(
        EventSubRawEvent message,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (
            message is null
            || !string.Equals(
                message.MessageType,
                NotificationMessageType,
                StringComparison.OrdinalIgnoreCase
            )
            || !string.Equals(
                message.SubscriptionType,
                VipGrantSubscription,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return;
        }

        var displayName = ReadDisplayName(message.Raw);
        if (string.IsNullOrWhiteSpace(displayName))
        {
            logger.LogWarning("EventSub channel.vip.add без user_name пропущен");
            return;
        }

        await hubContext.Clients.All.VipAlert(new VipAlertEvent { DisplayName = displayName });
    }

    private static string? ReadDisplayName(JsonElement raw)
    {
        if (
            raw.ValueKind != JsonValueKind.Object
            || !raw.TryGetProperty("payload", out var payload)
            || payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("event", out var eventElement)
            || eventElement.ValueKind != JsonValueKind.Object
            || !eventElement.TryGetProperty("user_name", out var nameElement)
            || nameElement.ValueKind != JsonValueKind.String
        )
        {
            return null;
        }

        return nameElement.GetString();
    }
}
