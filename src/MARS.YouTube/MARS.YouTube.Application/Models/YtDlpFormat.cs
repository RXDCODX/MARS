namespace MARS.YouTube.Application.Models;

/// <summary>
/// Формат потока, извлечённый из <c>formats[]</c> ответа yt-dlp.
/// </summary>
public sealed record YtDlpFormat(
    string FormatId,
    string Container,
    double BitsPerSecond,
    int Width,
    int Height,
    bool IsAudioOnly
);
