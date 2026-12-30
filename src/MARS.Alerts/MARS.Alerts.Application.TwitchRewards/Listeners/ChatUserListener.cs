using MARS.Alerts.Application.TwitchRewards;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Alerts.Application.TwitchRewards.Listeners;

/// <summary>
/// Принимает обычные сообщения Twitch-чата и передаёт их общему менеджеру
/// наград. Менеджер активирует OnTwitchMessage у каждого подписанного обработчика.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class ChatUserListener(
    IRewardEventManager eventManager,
    ILogger<ChatUserListener> logger
) : MarsEventListener<ChatEventMessageEvent>
{
    protected override Task HandleCore(ChatEventMessageEvent message, CancellationToken ct)
    {
        if (message is null || string.IsNullOrWhiteSpace(message.UserId))
        {
            logger.LogWarning("Chat message has no deserializable user, skipped");
            return Task.CompletedTask;
        }

        return eventManager.HandleTwitchChatMessageAsync(message, ct);
    }
}
