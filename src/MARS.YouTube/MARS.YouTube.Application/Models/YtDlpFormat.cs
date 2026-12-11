namespace MARS.YouTube.Application.Models;

/// <summary>
/// Формат потока, извлечённый из <c>formats[]</c> ответа yt-dlp.
/// </summary>
/// <remarks>
/// <see cref="IsAudioOnly"/> выводится из кодеков: yt-dlp помечает
/// видео-дорожку как <c>none</c> у аудио-потоков и аудио-дорожку как
/// <c>none</c> у video-only. Поэтому muxed-формат (например, 18) не является
/// ни аудио, ни «пустым видео» и должен нести оба флага.
/// </remarks>
public sealed record YtDlpFormat(
    string FormatId,
    string Container,
    double BitsPerSecond,
    int Width,
    int Height,
    bool HasAudio,
    bool HasVideo
)
{
    public bool IsAudioOnly => HasAudio && !HasVideo;
}
