using System;
using System.Collections.Generic;
using System.Linq;

namespace MARS.Twitch.Infrastructure.Services.EventSub;

/// <summary>
/// Обязательные подписки EventSub и проверка их наличия. Список один на всё:
/// создание подписок и периодический контроль читают его отсюда, поэтому они
/// не расходятся.
/// </summary>
internal static class EventSubSubscriptionPlan
{
    internal enum ConditionKind
    {
        Broadcaster,
        RaidToBroadcaster,
        BroadcasterAndModerator,
    }

    internal sealed record Subscription(string Type, string Version, ConditionKind Condition);

    internal static readonly IReadOnlyList<Subscription> Required =
    [
        new("channel.raid", "1", ConditionKind.RaidToBroadcaster),
        new("stream.online", "1", ConditionKind.Broadcaster),
        new("stream.offline", "1", ConditionKind.Broadcaster),
        new("channel.channel_points_custom_reward_redemption.add", "1", ConditionKind.Broadcaster),
        new("channel.moderator.add", "1", ConditionKind.Broadcaster),
        new("channel.vip.add", "1", ConditionKind.Broadcaster),
        new("channel.follow", "2", ConditionKind.BroadcasterAndModerator),
    ];

    /// <summary>
    /// Типы обязательных подписок, которых нет в списке Twitch или которые не
    /// активны. Статус сравнивается без учёта регистра, повторы по типу
    /// схлопываются.
    /// </summary>
    internal static IReadOnlyList<string> FindMissing(
        IEnumerable<(string Type, string Status)> existing
    )
    {
        var enabled = existing
            .Where(e => string.Equals(e.Status, "enabled", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.Type)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return Required.Select(r => r.Type).Where(t => !enabled.Contains(t)).ToArray();
    }
}
