namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Один доступный формат потока yt-dlp.
/// </summary>
public sealed record YouTubeFormatDto(
    string FormatId,
    string Container,
    double BitsPerSecond,
    int Width,
    int Height,
    bool IsAudioOnly,
    bool HasAudio,
    bool HasVideo
);
