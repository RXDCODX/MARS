using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>Метаданные одного вида медиа в таблице кеша.</summary>
public sealed record YouTubeCacheMediaRecord(
    string VideoId,
    YouTubeMediaKind Kind,
    string? Container,
    string? FormatId,
    long TotalBytes,
    DateTimeOffset LastAccessUtc
);
