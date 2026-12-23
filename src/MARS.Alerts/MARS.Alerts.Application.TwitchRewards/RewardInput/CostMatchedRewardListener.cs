using MARS.Alerts.Application.TwitchRewards.RewardInput;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using MARS.Twitch.Models;

namespace MARS.Alerts.Application.TwitchRewards.RewardInput;

/// <summary>
/// Потребитель погашений наград без текста пользователя: показывает алерт,
/// у которого заявлена та же цена в баллах канала.
/// </summary>
public sealed class CostMatchedRewardListener(RewardBoundAlertDispatcher dispatcher)
    : MarsEventListener<RewardRedeemedEvent>
{
    protected override async Task HandleCore(RewardRedeemedEvent rewardEvent, CancellationToken ct)
    {
        if (rewardEvent is null)
        {
            return;
        }

        var user =
            rewardEvent.User
            ?? new TwitchUserDto
            {
                TwitchId = rewardEvent.UserId,
                UserLogin = rewardEvent.UserName,
                DisplayName = rewardEvent.UserName,
            };

        await dispatcher.DispatchRedemptionAsync(rewardEvent, user, ct);
    }
}
