namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Трек из плейлиста, разрешённого yt-dlp по произвольной поддерживаемой ссылке.
/// </summary>
public sealed record YtDlpPlaylistItemDto(
    string MediaId,
    string Title,
    string Author,
    double DurationSeconds,
    string? ThumbnailUrl,
    string Url
);
