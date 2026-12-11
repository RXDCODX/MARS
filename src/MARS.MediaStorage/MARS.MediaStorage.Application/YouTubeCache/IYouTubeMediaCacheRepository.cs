using MARS.MediaStorage.Domain.Entities;

namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Хранилище метаданных и статусов предварительного кеша YouTube.
/// </summary>
public interface IYouTubeMediaCacheRepository
{
    Task<YouTubeMediaCacheEntry?> GetAsync(
        string videoId,
        CancellationToken cancellationToken = default
    );

    Task AddAsync(YouTubeMediaCacheEntry entry, CancellationToken cancellationToken = default);

    Task UpdateAsync(YouTubeMediaCacheEntry entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// Переводит <c>Ready/Queued/Downloading</c> в <c>Evicted</c>: после рестарта
    /// память пуста, и старые статусы не должны выглядеть готовыми.
    /// </summary>
    Task<int> ResetToEvictedAsync(
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default
    );
}
