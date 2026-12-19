namespace MARS.SoundRequest.Application.YouTubeCache;

/// <summary>
/// Единые имена и типы содержимого для публичной отдачи кеша.
/// </summary>
public static class YouTubeCachePaths
{
    private static readonly string[] AllowedExtensions =
    [
        "m4a",
        "mp4",
        "webm",
        "mkv",
        "opus",
        "mp3",
        "flac",
    ];

    public static string DefaultExtension(Domain.Entities.YouTubeMediaKind kind) =>
        kind == Domain.Entities.YouTubeMediaKind.Video ? "mp4" : "m4a";

    public static string FileName(
        Domain.Entities.YouTubeMediaKind kind,
        string? container = null
    ) => $"{KindName(kind)}.{Extension(kind, container)}";

    public static string Extension(Domain.Entities.YouTubeMediaKind kind, string? container)
    {
        var normalized = NormalizeContainer(container);

        return normalized is not null && AllowedExtensions.Contains(normalized)
            ? normalized
            : DefaultExtension(kind);
    }

    public static string ContentType(Domain.Entities.YouTubeMediaKind kind, string? container)
    {
        var extension = Extension(kind, container);

        return extension switch
        {
            "m4a" => "audio/mp4",
            "mp4" => "video/mp4",
            "webm" => kind == Domain.Entities.YouTubeMediaKind.Video ? "video/webm" : "audio/webm",
            "opus" => "audio/ogg",
            "mp3" => "audio/mpeg",
            "flac" => "audio/flac",
            "mkv" => "video/x-matroska",
            _ => kind == Domain.Entities.YouTubeMediaKind.Video ? "video/mp4" : "audio/mp4",
        };
    }

    public static string KindName(Domain.Entities.YouTubeMediaKind kind) =>
        kind == Domain.Entities.YouTubeMediaKind.Video ? "video" : "audio";

    /// <summary>Относительная ссылка на файл в кеше с реальным расширением.</summary>
    public static string MediaUrl(
        string publicPathPrefix,
        string videoId,
        Domain.Entities.YouTubeMediaKind kind,
        string? container = null
    )
    {
        var prefix = string.IsNullOrWhiteSpace(publicPathPrefix)
            ? "/api/SoundRequest/cache"
            : publicPathPrefix.TrimEnd('/');

        return $"{prefix}/{videoId}/{FileName(kind, container)}";
    }

    public static string? NormalizeContainer(string? container)
    {
        if (string.IsNullOrWhiteSpace(container))
        {
            return null;
        }

        var value = container.Trim().TrimStart('.').ToLowerInvariant();
        var separator = value.IndexOf('/');
        if (separator > 0)
        {
            value = value[..separator];
        }

        return value.Length == 0 ? null : value;
    }
}
