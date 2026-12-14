namespace MARS.Steam.Application.Models;

/// <summary>Стример со своими целями: один ответ на весь экран управления.</summary>
public sealed record SteamStreamerDto(
    long Id,
    string TwitchLogin,
    string? TwitchId,
    string? DiscordGuildId,
    string? DiscordChannelId,
    bool IsEnabled,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<SteamTargetDto> Targets
);
