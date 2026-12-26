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
        new("channel.prediction.begin", "1", ConditionKind.Broadcaster),
        new("channel.prediction.progress", "1", ConditionKind.Broadcaster),
        new("channel.prediction.lock", "1", ConditionKind.Broadcaster),
        new("channel.prediction.end", "1", ConditionKind.Broadcaster),
    ];

    /// <summary>
    /// Типы обязательных подписок, которых нет в списке Twitch или которые не
    /// активны. Сравниваются и тип, и версия: подписка устаревшей версии
    /// считается отсутствующей. Статус, тип и версия сравниваются без учёта
    /// регистра, повторы схлопываются.
    /// </summary>
    internal static IReadOnlyList<string> FindMissing(
        IEnumerable<(string Type, string Version, string Status)> existing
    )
    {
        var enabled = existing
            .Where(e => string.Equals(e.Status, "enabled", StringComparison.OrdinalIgnoreCase))
            .Select(e => (Type: e.Type.ToLowerInvariant(), Version: e.Version.ToLowerInvariant()))
            .ToHashSet();

        return Required
            .Where(r =>
                !enabled.Contains((r.Type.ToLowerInvariant(), r.Version.ToLowerInvariant()))
            )
            .Select(r => r.Type)
            .ToArray();
    }
}
