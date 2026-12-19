namespace MARS.SoundRequest.Application.YouTubeCache;

/// <summary>Состояние кеша ролика YouTube.</summary>
public sealed record YouTubeCacheInfo(
    string VideoId,
    string Status,
    string MediaUrl,
    string MediaKind,
    string AudioStatus,
    string VideoStatus,
    string? FailureReason
);
