namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>Открытый поток кеша вместе с длиной и типом содержимого.</summary>
public sealed record YouTubeCachedMedia(Stream Stream, long Length, string ContentType);
