namespace MARS.YouTube.Application.Models;

/// <summary>
/// Запрос на скачивание одного видео.
/// </summary>
/// <remarks>
/// <paramref name="WithAudio"/> относится к явно выбранному видео-формату: без
/// него video-only поток (137/299, <c>acodec=none</c>) даёт файл без звука.
/// </remarks>
public sealed record YtDlpDownloadRequest(
    string VideoId,
    YouTubeDownloadKind Kind,
    int MaxHeight,
    string? FormatId,
    bool WithAudio = false,
    string? SourceUrl = null,
    bool FastRetry = false
);
