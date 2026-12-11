namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>Открытый файл кеша.</summary>
public sealed record YouTubeCacheReadResult(
    ChunkedBufferStream Stream,
    long Length,
    string? FormatId,
    string? Container
);
