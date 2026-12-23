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

/// <summary>Награда канала, которой управляет текущий ClientId.</summary>
public sealed record RewardRef(string Id);

/// <summary>Ожидающее погашение: кто, сколько баллов и какой идентификатор.</summary>
public sealed record RedemptionRef(string Id, string UserId, long Cost);

/// <summary>Страница ожидающих погашений и курсор следующей страницы.</summary>
public sealed record RedemptionPage(IReadOnlyList<RedemptionRef> Items, string? Cursor);

/// <summary>Отменённое погашение: идентификатор и возвращённые баллы.</summary>
public sealed record CanceledRedemption(string Id, long Cost);
