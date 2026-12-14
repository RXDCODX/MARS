namespace MARS.Steam.Application.Models;

/// <summary>Создание и правка стримера. <c>null</c> в полях правки означает «не менять».</summary>
public sealed record SteamStreamerRequest(
    string TwitchLogin,
    string? TwitchId = null,
    string? DiscordGuildId = null,
    string? DiscordChannelId = null,
    bool IsEnabled = true
);
