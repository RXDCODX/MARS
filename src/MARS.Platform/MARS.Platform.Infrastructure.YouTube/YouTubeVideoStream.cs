using System.Diagnostics.CodeAnalysis;

namespace MARS.Platform.Infrastructure.YouTube;

/// <remarks>
/// <paramref name="HasAudio"/> отличает muxed-формат (например, 18) от
/// video-only (137/299). Для video-only скачивание обязано докачать аудио,
/// иначе оверлей получает файл без звука.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed record YouTubeVideoStream(
    string FormatId,
    string Container,
    int Width,
    int Height,
    long BitsPerSecond,
    bool HasAudio = false
);
