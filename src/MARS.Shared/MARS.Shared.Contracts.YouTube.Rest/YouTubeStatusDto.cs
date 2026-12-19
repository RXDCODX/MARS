namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Состояние бинаря yt-dlp и его обновления.
/// </summary>
public sealed record YouTubeStatusDto(
    string YtDlpVersion,
    string UpdateChannel,
    DateTimeOffset? LastUpdateCheckUtc,
    DateTimeOffset? LastUpdatedUtc,
    bool ProxyConfigured,
    bool PoTokenProviderConfigured = false,
    bool PoTokenPluginPresent = false,
    bool CookiesConfigured = false
);
