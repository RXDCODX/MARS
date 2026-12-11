namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>Открытый поток кеша вместе с реальным именем файла и типом содержимого.</summary>
public sealed record YouTubeCachedMedia(
    Stream Stream,
    long Length,
    string ContentType,
    string FileName
);
