namespace MARS.YouTube.Application.Models;

/// <summary>
/// Запрос на скачивание одного видео.
/// </summary>
public sealed record YtDlpDownloadRequest(
    string VideoId,
    YouTubeDownloadKind Kind,
    int MaxHeight,
    string? FormatId
);
