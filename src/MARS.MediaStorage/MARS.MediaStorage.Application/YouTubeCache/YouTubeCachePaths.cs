namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Единые имена и типы содержимого для публичной отдачи кеша и событий.
/// </summary>
public static class YouTubeCachePaths
{
    public const string AudioFileName = "audio.m4a";

    public const string VideoFileName = "video.mp4";

    public static string FileName(YouTubeMediaKind kind) =>
        kind == YouTubeMediaKind.Video ? VideoFileName : AudioFileName;

    public static string ContentType(YouTubeMediaKind kind) =>
        kind == YouTubeMediaKind.Video ? "video/mp4" : "audio/mp4";

    public static string KindName(YouTubeMediaKind kind) =>
        kind == YouTubeMediaKind.Video ? "video" : "audio";

    /// <summary>Относительная ссылка на файл в кеше.</summary>
    public static string MediaUrl(string publicPathPrefix, string videoId, YouTubeMediaKind kind)
    {
        var prefix = string.IsNullOrWhiteSpace(publicPathPrefix)
            ? "/api/MediaStorage/cache"
            : publicPathPrefix.TrimEnd('/');

        return $"{prefix}/{videoId}/{FileName(kind)}";
    }
}
