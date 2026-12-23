using MARS.Twitch.Models;
using Microsoft.Extensions.Logging;

namespace MARS.Twitch.Infrastructure.Services.Rewards;

/// <summary>
/// Возвращает все ожидающие погашения наград канала одного пользователя:
/// обходит управляемые награды, листает UNFULFILLED-погашения и отменяет их
/// пачками не больше 50 (лимит Helix). Сбой одной награды не останавливает
/// остальные, но делает итог неуспешным.
/// </summary>
public sealed class PendingRedemptionRefunder(
    ITwitchRedemptionApi redemptionApi,
    ILogger<PendingRedemptionRefunder> logger
)
{
    private const int MaxRedemptionsPerCancel = 50;

    public async Task<UserRefundResult> RefundAsync(string userId, CancellationToken ct)
    {
        IReadOnlyList<RewardRef> rewards;
        try
        {
            rewards = await redemptionApi.GetManageableRewardsAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load manageable channel rewards for refund");
            return new UserRefundResult(false, 0, 0);
        }

        var success = true;
        var refundedCount = 0;
        long refundedPoints = 0;

        foreach (var reward in rewards)
        {
            try
            {
                var redemptions = await GetUserRedemptionsAsync(reward.Id, userId, ct);
                foreach (var chunk in redemptions.Chunk(MaxRedemptionsPerCancel))
                {
                    var canceled = await redemptionApi.CancelRedemptionsAsync(
                        reward.Id,
                        chunk.Select(redemption => redemption.Id).ToList(),
                        ct
                    );
                    refundedCount += canceled.Count;
                    refundedPoints += canceled.Sum(redemption => redemption.Cost);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                success = false;
                logger.LogError(
                    ex,
                    "Failed to refund pending redemptions of reward {RewardId}",
                    reward.Id
                );
            }
        }

        return new UserRefundResult(success, refundedCount, refundedPoints);
    }

    private async Task<List<RedemptionRef>> GetUserRedemptionsAsync(
        string rewardId,
        string userId,
        CancellationToken ct
    )
    {
        var matches = new List<RedemptionRef>();
        string? cursor = null;
        do
        {
            var page = await redemptionApi.GetUnfulfilledRedemptionsAsync(rewardId, cursor, ct);
            matches.AddRange(page.Items.Where(item => item.UserId == userId));
            cursor = page.Cursor;
        } while (!string.IsNullOrEmpty(cursor));

        return matches;
    }
}
