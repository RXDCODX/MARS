namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Сценарии предварительного кеша YouTube: идемпотентный запрос прогрева,
/// статус и открытие файла из памяти.
/// </summary>
public interface IYouTubeMediaCache
{
    Task<YouTubeCacheInfo> EnsureAsync(
        string videoId,
        string url,
        bool wantVideo,
        CancellationToken cancellationToken = default
    );

    Task<YouTubeCacheInfo?> GetStatusAsync(
        string videoId,
        CancellationToken cancellationToken = default
    );

    Task<YouTubeCachedMedia?> OpenMediaAsync(
        string videoId,
        YouTubeMediaKind kind,
        CancellationToken cancellationToken = default
    );

    /// <summary>Сбрасывает статусы прошлого запуска и очищает память.</summary>
    Task ResetOnStartupAsync(CancellationToken cancellationToken = default);
}
