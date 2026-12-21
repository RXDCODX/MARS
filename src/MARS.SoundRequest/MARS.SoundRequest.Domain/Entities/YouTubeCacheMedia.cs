namespace MARS.SoundRequest.Domain.Entities;

/// <summary>
/// Метаданные закешированного медиа YouTube. Байты лежат в
/// <see cref="YouTubeCacheChunk" /> чанками.
/// </summary>
public sealed class YouTubeCacheMedia
{
    public string VideoId { get; set; } = string.Empty;

    public YouTubeMediaKind Kind { get; set; }

    public string? Container { get; set; }

    public string? FormatId { get; set; }

    public long TotalBytes { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset LastAccessUtc { get; set; } = DateTimeOffset.UtcNow;
}
