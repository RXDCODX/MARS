using MARS.Alerts.Application.TwitchRewards;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Alerts.Application.TwitchRewards.Listeners;

/// <summary>
/// Wolverine listener сырых EventSub-фреймов, пересылаемых MARS.TwitchCore.
/// Передаёт входящий Twitch event всем подписчикам RewardHandlerBase.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TwitchEventSubListener(
    IRewardEventManager eventManager,
    ILogger<TwitchEventSubListener> logger
) : MarsEventListener<EventSubRawEvent>
{
    protected override Task HandleCore(
        EventSubRawEvent eventSubEvent,
        CancellationToken cancellationToken
    )
    {
        if (eventSubEvent is null)
        {
            logger.LogWarning("Twitch EventSub frame could not be deserialized, skipped");
            return Task.CompletedTask;
        }

        logger.LogDebug(
            "Twitch EventSub frame received: event={EventName}, subscription={SubscriptionType}, "
                + "messageType={MessageType}, messageId={MessageId}",
            eventSubEvent.EventName,
            eventSubEvent.SubscriptionType,
            eventSubEvent.MessageType,
            eventSubEvent.MessageId
        );

        return eventManager.HandleTwitchEventAsync(eventSubEvent, cancellationToken);
    }
}
