using MARS.Alerts.Application.TwitchRewards.RewardInput;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using MARS.Twitch.Models;

namespace MARS.Alerts.Application.TwitchRewards.RewardInput;

/// <summary>
/// Потребитель сообщений, отправленных через награду: показывает алерт,
/// привязанный к этой награде.
/// </summary>
public sealed class RewardInputMessageListener(RewardBoundAlertDispatcher dispatcher)
    : MarsEventListener<RewardInputChatMessageEvent>
{
    protected override async Task HandleCore(
        RewardInputChatMessageEvent message,
        CancellationToken ct
    )
    {
        if (message?.Message is null)
        {
            return;
        }

        await dispatcher.DispatchRewardInputAsync(message.Message, ToUser(message.Message), ct);
    }

    private static TwitchUserDto ToUser(ChatEventMessageEvent chatEventMessage) =>
        new()
        {
            TwitchId = chatEventMessage.UserId,
            UserLogin = chatEventMessage.UserName,
            DisplayName = chatEventMessage.UserName,
            ChatColor = chatEventMessage.ChatColor,
            IsModerator = chatEventMessage.IsModerator,
            IsVip = chatEventMessage.IsVip,
        };
}
