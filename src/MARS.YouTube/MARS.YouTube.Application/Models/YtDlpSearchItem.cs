namespace MARS.YouTube.Application.Models;

/// <summary>
/// Видео из плоского списка yt-dlp (поиск, плейлист).
/// </summary>
public sealed record YtDlpSearchItem(
    string VideoId,
    string Title,
    string Author,
    double DurationSeconds,
    string? ThumbnailUrl,
    string? Url = null
);
