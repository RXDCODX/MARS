namespace MARS.Twitch.Infrastructure.Services.ChannelRewards;

/// <summary>
/// Строит план привязки MediaStorage-алертов к наградам Twitch по стоимости.
/// </summary>
public static class TwitchRewardAlertBindings
{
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
            foreach (var (_, rewardId) in group)
            {
                if (Guid.TryParse(rewardId, out var id) && id != Guid.Empty)
                {
                    ids.Add(id);
                }
            }

            if (ids.Count == 1)
            {
                bindings[group.Key] = ids.Single();
            }
            else if (ids.Count > 1)
            {
                ambiguousCosts.Add(group.Key);
            }
        }

        return (bindings, ambiguousCosts.ToList());
    }
}
