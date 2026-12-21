using MARS.Shared.Constants.Twitch;

namespace MARS.Shared.Constants.Twitch;

public static class EmoteProviderConstants
{
    public const string SevenTv = "7tv";

    public const string Bttv = "bttv";

    public const string Ffz = "ffz";

    public const string Twitch = "twitch";

    public const string GlobalScope = "global";

    public const string ChannelScope = "channel";

    public const string HttpClientName = "emote-catalog";

    public static readonly TimeSpan RefreshInterval = TimeSpan.FromDays(1);

    public const int MaxImageBytes = 5 * 1024 * 1024;
}
