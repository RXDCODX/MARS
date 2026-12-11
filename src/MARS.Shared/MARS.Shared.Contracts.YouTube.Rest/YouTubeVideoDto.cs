namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Метаданные одного видео YouTube.
/// </summary>
public sealed record YouTubeVideoDto(
    string VideoId,
    string Title,
    string Author,
    double DurationSeconds,
    string? ThumbnailUrl,
    string Url,
    bool IsLive
);
