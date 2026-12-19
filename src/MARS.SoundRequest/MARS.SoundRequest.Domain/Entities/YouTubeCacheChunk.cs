namespace MARS.SoundRequest.Domain.Entities;

/// <summary>Один чанк медиа YouTube в PostgreSQL.</summary>
public sealed class YouTubeCacheChunk
{
    public string VideoId { get; set; } = string.Empty;

    public YouTubeMediaKind Kind { get; set; }

    public int ChunkIndex { get; set; }

    public byte[] Data { get; set; } = [];
}
