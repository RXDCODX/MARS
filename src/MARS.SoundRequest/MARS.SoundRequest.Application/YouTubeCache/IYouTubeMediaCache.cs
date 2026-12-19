namespace MARS.SoundRequest.Application.YouTubeCache;

/// <summary>Фасад локального RAM/БД-кеша YouTube в SoundRequest.</summary>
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
        Domain.Entities.YouTubeMediaKind kind,
        CancellationToken cancellationToken = default
    );

    /// <summary>Просит фоновый воркер пересчитать окно кеша.</summary>
    void RequestReconcile();
}
