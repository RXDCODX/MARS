namespace MARS.YouTube.Application.Models;

/// <summary>
/// Метаданные видео вместе со списком форматов.
/// </summary>
public sealed record YtDlpVideoInfo(
    string VideoId,
    string Title,
    string Author,
    double DurationSeconds,
    string? ThumbnailUrl,
    bool IsLive,
    IReadOnlyList<YtDlpFormat> Formats,
    string? Url = null
);
