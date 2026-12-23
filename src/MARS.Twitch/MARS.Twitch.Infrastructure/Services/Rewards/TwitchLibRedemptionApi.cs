using MARS.Shared.Constants.Twitch;
using TwitchLib.Api.Helix.Models.ChannelPoints.UpdateCustomRewardRedemptionStatus;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.Rewards;

/// <summary>
/// Helix-адаптер возврата погашений: токен берётся у <see cref="TokenService"/>,
/// потому что Twitch отклонит запрос без действующего токена владельца канала.
/// </summary>
public sealed class TwitchLibRedemptionApi(ITwitchAPI api, TokenService tokenService)
    : ITwitchRedemptionApi
{
    private const string UnfulfilledStatus = "UNFULFILLED";

    public async Task<IReadOnlyList<RewardRef>> GetManageableRewardsAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var response = await api.Helix.ChannelPoints.GetCustomRewardAsync(
            TwitchConstants.ChannelId,
            onlyManageableRewards: true,
            accessToken: AccessToken
        );

        return response.Data.Select(reward => new RewardRef(reward.Id)).ToList();
    }

    public async Task<RedemptionPage> GetUnfulfilledRedemptionsAsync(
        string rewardId,
        string? after,
        CancellationToken ct
    )
    {
        ct.ThrowIfCancellationRequested();
        var response = await api.Helix.ChannelPoints.GetCustomRewardRedemptionAsync(
            TwitchConstants.ChannelId,
            rewardId,
            status: UnfulfilledStatus,
            after: after,
            accessToken: AccessToken
        );

        var items = response
            .Data.Select(redemption => new RedemptionRef(
                redemption.Id,
                redemption.UserId,
                redemption.Reward.Cost
            ))
            .ToList();
        var cursor = string.IsNullOrWhiteSpace(response.Pagination?.Cursor)
            ? null
            : response.Pagination.Cursor;

        return new RedemptionPage(items, cursor);
    }

    public async Task<IReadOnlyList<CanceledRedemption>> CancelRedemptionsAsync(
        string rewardId,
        IReadOnlyList<string> redemptionIds,
        CancellationToken ct
    )
    {
        ct.ThrowIfCancellationRequested();
        var response = await api.Helix.ChannelPoints.UpdateRedemptionStatusAsync(
            TwitchConstants.ChannelId,
            rewardId,
            redemptionIds.ToList(),
            new UpdateCustomRewardRedemptionStatusRequest
            {
                Status = TwitchLib.Api.Core.Enums.CustomRewardRedemptionStatus.CANCELED,
            },
            AccessToken
        );

        return response
            .Data.Select(redemption => new CanceledRedemption(
                redemption.Id,
                redemption.Reward.Cost
            ))
            .ToList();
    }

    private string AccessToken =>
        tokenService.Token?.AccessToken
        ?? throw new InvalidOperationException("Twitch access token is not available");
}
