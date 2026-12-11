namespace MARS.YouTube.Application.Models;

/// <summary>
/// Состояние бинаря yt-dlp на момент запроса.
/// </summary>
public sealed record YtDlpBinaryStatus(
    string? Version,
    string UpdateChannel,
    DateTimeOffset? LastUpdateCheckUtc,
    DateTimeOffset? LastUpdatedUtc,
    bool IsReady
);
