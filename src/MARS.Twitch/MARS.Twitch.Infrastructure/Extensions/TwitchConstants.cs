using System.Collections.Concurrent;
using MARS.Shared.Contracts;

namespace MARS.Twitch.Infrastructure.Extensions;

public static class TwitchConstants
{
    public const string ChannelId = MARS.Shared.Contracts.TwitchConstants.ChannelId;
    public const string Channel = MARS.Shared.Contracts.TwitchConstants.Channel;
    public const string BotName = MARS.Shared.Contracts.TwitchConstants.BotName;
    public const string BotId = MARS.Shared.Contracts.TwitchConstants.BotId;
    public const string SevenTvUserId = MARS.Shared.Contracts.TwitchConstants.SevenTvUserId;

    /// <summary>
    /// Blacklisted user IDs. Updated by TwitchBlackListService.
    /// </summary>
    public static ConcurrentBag<string> BlackListedUserIds { get; set; } = [];
}
