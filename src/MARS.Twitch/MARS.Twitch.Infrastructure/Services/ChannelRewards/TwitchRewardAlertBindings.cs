namespace MARS.Twitch.Infrastructure.Services.ChannelRewards;

/// <summary>
/// Строит план привязки MediaStorage-алертов к наградам Twitch по стоимости.
/// </summary>
public static class TwitchRewardAlertBindings
{
    public static IReadOnlyList<(int Cost, string? RewardId)> ApplyChanges(
        IEnumerable<(int Cost, string? RewardId)> remote,
        IEnumerable<string> deletedRewardIds,
        IEnumerable<(int Cost, string? RewardId)> upsertedRewards
    )
    {
        var upserted = upsertedRewards.ToList();
        var excludedIds = new HashSet<string>(
            deletedRewardIds.Where(id => !string.IsNullOrWhiteSpace(id)),
            StringComparer.OrdinalIgnoreCase
        );
        foreach (var (_, rewardId) in upserted)
        {
            if (!string.IsNullOrWhiteSpace(rewardId))
            {
                excludedIds.Add(rewardId);
            }
        }

        return remote
            .Where(r => r.RewardId is null || !excludedIds.Contains(r.RewardId))
            .Concat(upserted)
            .ToList();
    }

    public static (
        IReadOnlyDictionary<int, Guid> Bindings,
        IReadOnlyList<int> AmbiguousCosts
    ) Build(IEnumerable<(int Cost, string? RewardId)> rewards)
    {
        var bindings = new SortedDictionary<int, Guid>();
        var ambiguousCosts = new SortedSet<int>();

        foreach (var group in rewards.Where(r => r.Cost > 0).GroupBy(r => r.Cost))
        {
            var ids = new HashSet<Guid>();
            var hasInvalidId = false;
            foreach (var (_, rewardId) in group)
            {
                if (Guid.TryParse(rewardId, out var id) && id != Guid.Empty)
                {
                    ids.Add(id);
                }
                else
                {
                    hasInvalidId = true;
                }
            }

            if (ids.Count == 1 && !hasInvalidId)
            {
                bindings[group.Key] = ids.Single();
            }
            else if (ids.Count > 1 || (ids.Count == 1 && hasInvalidId))
            {
                ambiguousCosts.Add(group.Key);
            }
        }

        return (bindings, ambiguousCosts.ToList());
    }
}
