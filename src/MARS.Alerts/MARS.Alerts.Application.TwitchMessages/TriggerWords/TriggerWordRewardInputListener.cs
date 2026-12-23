using MARS.Alerts.Application.TwitchMessages.TriggerWords;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Alerts.Application.TwitchMessages.TriggerWords;

/// <summary>
/// Потребитель сообщений, отправленных через награду: проверяет ключевые слова
/// алертов на texte сообщения из <see cref="RewardInputChatMessageEvent"/>.
/// </summary>
public sealed class TriggerWordRewardInputListener(TriggerWordAlertDispatcher dispatcher)
    : MarsEventListener<RewardInputChatMessageEvent>
{
    protected override async Task HandleCore(
        RewardInputChatMessageEvent message,
        CancellationToken ct
    )
    {
        if (message?.Message is null || string.IsNullOrWhiteSpace(message.Message.Message))
        {
            return;
        }

        await dispatcher.DispatchAsync(message.Message, ct);
    }
}
