namespace MARS.Platform.Infrastructure.Grpc.MediaStorage;

/// <summary>
/// Состояние предварительного RAM-кеша YouTube, как его видит другой сервис.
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
