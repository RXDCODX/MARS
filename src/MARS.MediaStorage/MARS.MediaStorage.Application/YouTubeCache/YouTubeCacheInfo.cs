namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Состояние кеша ролика для gRPC, REST и события готовности.
/// </summary>
public sealed record YouTubeCacheInfo(
    string VideoId,
    string Status,
    string MediaUrl,
    string MediaKind,
    string Title,
    double DurationSeconds,
    string? ArtworkUrl,
    string AudioStatus,
    string VideoStatus,
    string? FailureReason
);
