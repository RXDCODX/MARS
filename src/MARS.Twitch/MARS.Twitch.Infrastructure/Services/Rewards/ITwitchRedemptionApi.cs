namespace MARS.Twitch.Infrastructure.Services.Rewards;

/// <summary>
/// Узкая обёртка над Helix-методами наград канала, нужными возврату
/// ожидающих погашений. Реализуется <see cref="TwitchLibRedemptionApi"/>;
/// в тестах подменяется без сети и TwitchLib.
/// </summary>
public interface ITwitchRedemptionApi
{
    Task<IReadOnlyList<RewardRef>> GetManageableRewardsAsync(CancellationToken ct);

    Task<RedemptionPage> GetUnfulfilledRedemptionsAsync(
        string rewardId,
        string? after,
        CancellationToken ct
    );

    Task<IReadOnlyList<CanceledRedemption>> CancelRedemptionsAsync(
        string rewardId,
        IReadOnlyList<string> redemptionIds,
        CancellationToken ct
    );
}
