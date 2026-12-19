using MARS.SoundRequest.Application.YouTubeCache;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>Открытый файл RAM-кеша.</summary>
public sealed record YouTubeCacheReadResult(
    ChunkedBufferStream Stream,
    long Length,
    string? FormatId,
    string? Container
);
