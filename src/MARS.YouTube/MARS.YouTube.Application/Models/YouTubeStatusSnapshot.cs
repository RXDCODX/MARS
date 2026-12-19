namespace MARS.YouTube.Application.Models;

/// <summary>
/// Снимок состояния yt-dlp для <c>GET /api/YouTube/status</c>.
/// </summary>
public sealed record YouTubeStatusSnapshot(
    string? YtDlpVersion,
    string UpdateChannel,
    DateTimeOffset? LastUpdateCheckUtc,
    DateTimeOffset? LastUpdatedUtc,
    bool ProxyConfigured,
    bool PoTokenProviderConfigured = false,
    bool PoTokenPluginPresent = false,
    bool CookiesConfigured = false
);
