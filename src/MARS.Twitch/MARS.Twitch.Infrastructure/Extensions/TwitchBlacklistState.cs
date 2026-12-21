using System.Collections.Concurrent;

namespace MARS.Twitch.Infrastructure.Extensions;

/// <summary>
/// Изменяемое runtime-состояние черного списка Twitch. Константы канала
/// и бота живут в <see cref="MARS.Shared.Constants.Twitch.TwitchConstants"/>.
/// </summary>
public static class TwitchBlacklistState
{
    /// <summary>
    /// Blacklisted user IDs. Updated by TwitchBlackListService.
    /// </summary>
    public static ConcurrentBag<string> BlackListedUserIds { get; set; } = [];
}
