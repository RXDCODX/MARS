namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Единые имена и типы содержимого для публичной отдачи кеша и событий.
/// </summary>
/// <remarks>
/// Контейнер берётся из реально выбранного yt-dlp-потока. Ошибка «opus под
/// именем audio.m4a» ломала воспроизведение в браузере: расширение, URL и MIME
/// обязаны совпадать.
/// </remarks>
public static class YouTubeCachePaths
{
    private static readonly string[] AllowedExtensions = ["m4a", "mp4", "webm", "mkv", "opus"];

    public static string DefaultExtension(YouTubeMediaKind kind) =>
        kind == YouTubeMediaKind.Video ? "mp4" : "m4a";

    public static string FileName(YouTubeMediaKind kind, string? container = null) =>
        $"{KindName(kind)}.{Extension(kind, container)}";

    public static string Extension(YouTubeMediaKind kind, string? container)
    {
        var normalized = NormalizeContainer(container);

        return normalized is not null && AllowedExtensions.Contains(normalized)
            ? normalized
            : DefaultExtension(kind);
    }

    public static string ContentType(YouTubeMediaKind kind, string? container)
    {
        // Расширение и MIME строятся из одного решения: неизвестный контейнер
        // даёт дефолтное расширение, и MIME обязан быть MIME этого расширения,
        // а не application/octet-stream поверх audio.m4a.
        var extension = Extension(kind, container);

        return extension switch
        {
            "m4a" => "audio/mp4",
            "mp4" => "video/mp4",
            "webm" => kind == YouTubeMediaKind.Video ? "video/webm" : "audio/webm",
            "opus" => "audio/ogg",
            "mkv" => "video/x-matroska",
            _ => kind == YouTubeMediaKind.Video ? "video/mp4" : "audio/mp4",
        };
    }

    public static string KindName(YouTubeMediaKind kind) =>
        kind == YouTubeMediaKind.Video ? "video" : "audio";

    /// <summary>Относительная ссылка на файл в кеше с реальным расширением.</summary>
    public static string MediaUrl(
        string publicPathPrefix,
        string videoId,
        YouTubeMediaKind kind,
        string? container = null
    )
    {
        var prefix = string.IsNullOrWhiteSpace(publicPathPrefix)
            ? "/api/MediaStorage/cache"
            : publicPathPrefix.TrimEnd('/');

        return $"{prefix}/{videoId}/{FileName(kind, container)}";
    }

    /// <summary>
    /// Приводит контейнер yt-dlp к нижнему регистру без точки. Неизвестное
    /// значение не подменяется здесь: <see cref="Extension"/> отдаёт дефолт,
    /// а <see cref="ContentType"/> — MIME этого дефолта, чтобы пара
    /// «расширение — content type» всегда совпадала.
    /// </summary>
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
