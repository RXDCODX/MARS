using MARS.Alerts.Application.TwitchRewards;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Alerts.Application.TwitchRewards.Listeners;

/// <summary>
/// Wolverine listener сообщений, отправленных через награды с текстовым вводом.
/// Отдельно активирует OnTwitchRewardInput, не смешивая reward-input с обычным чатом.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TwitchRewardInputListener(
    IRewardEventManager eventManager,
    ILogger<TwitchRewardInputListener> logger
) : MarsEventListener<RewardInputChatMessageEvent>
{
    protected override Task HandleCore(RewardInputChatMessageEvent message, CancellationToken ct)
    {
        if (message?.Message is null || string.IsNullOrWhiteSpace(message.Message.UserId))
        {
            logger.LogWarning("Twitch reward-input message has no deserializable user, skipped");
            return Task.CompletedTask;
        }

        return eventManager.HandleTwitchRewardInputAsync(message, ct);
    }
}
