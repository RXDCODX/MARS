namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal static class EmoteProviderConstants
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

internal static class EmoteCatalogRedisKeys
{
    public const string Catalog = "emotes:catalog:v1";
    public const string ImagePrefix = "emotes:image:";
    public const string SevenTvNames = "sevenTv:emotes";
    public const string SevenTvUpdatedChannel = "sevenTv:emotes:updated";
}
