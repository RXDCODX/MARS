using MARS.MediaStorage.Domain.Entities;
using MARS.Shared.Kernel.Concurrency;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Идемпотентный фасад предварительного RAM-кеша YouTube.
/// </summary>
/// <remarks>
/// Повторный <see cref="EnsureAsync"/> не ставит вторую загрузку: пока вид
/// находится в <c>Queued/Downloading</c> или уже <c>Ready</c>, запрос только
/// обновляет метаданные. Сериализация по <c>VideoId</c> убирает гонку двух
/// одновременных вызовов.
/// </remarks>
public sealed class YouTubeMediaCacheService(
    IYouTubeMediaCacheRepository repository,
    YouTubeMediaCacheStore store,
    IYouTubeMediaCachePrefetcher prefetcher,
    IOptions<YouTubeCacheOptions> options,
    TimeProvider timeProvider,
    IBusinessActivityLogger businessActivity,
    ILogger<YouTubeMediaCacheService> logger
) : IYouTubeMediaCache
{
    private readonly KeyedAsyncLock _videoLock = new();

    public async Task<YouTubeCacheInfo> EnsureAsync(
        string videoId,
        string url,
        bool wantVideo,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        using var key = await _videoLock.AcquireAsync(videoId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var entry = await repository.GetAsync(videoId, cancellationToken);
        var isNew = entry is null;

        entry ??= new YouTubeMediaCacheEntry
        {
            VideoId = videoId,
            Url = url,
            Title = url,
            CreatedAtUtc = now,
            LastAccessUtc = now,
        };

        // LRU-вытеснение не трогает БД: статус Ready там остаётся, а файла в
        // памяти уже нет. Сверяем память с БД и возвращаем Evicted, чтобы
        // Ensure поставил прогрев заново, а /cache не отдавал 404 под видом ready.
        ReconcileWithMemory(entry);

        var wantAudio = IsMissing(entry.AudioStatus);
        var needVideo = wantVideo && IsMissing(entry.VideoStatus);

        if (!string.Equals(entry.Url, url, StringComparison.Ordinal))
        {
            entry.Url = url;
        }

        if (wantAudio)
        {
            entry.AudioStatus = YouTubeMediaCacheStatus.Queued;
            entry.FailureReason = null;
        }

        if (needVideo)
        {
            entry.VideoStatus = YouTubeMediaCacheStatus.Queued;
            entry.FailureReason = null;
        }

        entry.LastAccessUtc = now;

        entry.UpdatedAtUtc = now;

        if (isNew)
        {
            await repository.AddAsync(entry, cancellationToken);
        }
        else
        {
            await repository.UpdateAsync(entry, cancellationToken);
        }

        if (wantAudio || needVideo)
        {
            prefetcher.Enqueue(
                new YouTubeCachePrefetchRequest(entry.VideoId, entry.Url, wantAudio, needVideo)
            );

            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "youtube-cache",
                    Action = "prefetch-requested",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "service",
                    ActorDisplayName = "MARS.MediaStorage",
                    Platform = "YouTube",
                    SubjectType = "youtube-video",
                    SubjectId = entry.VideoId,
                    Summary = "запрошен прогрев YouTube-ролика в кэш",
                    Metadata = new Dictionary<string, string?>
                    {
                        ["audio"] = wantAudio ? "true" : "false",
                        ["video"] = needVideo ? "true" : "false",
                        ["new"] = isNew ? "true" : "false",
                    },
                }
            );
        }

        return Map(entry);
    }

    public async Task<YouTubeCacheInfo?> GetStatusAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        var entry = await repository.GetAsync(videoId, cancellationToken);

        if (entry is null)
        {
            return null;
        }

        if (ReconcileWithMemory(entry))
        {
            entry.UpdatedAtUtc = timeProvider.GetUtcNow();
            await repository.UpdateAsync(entry, cancellationToken);
        }

        return Map(entry);
    }

    public Task<YouTubeCachedMedia?> OpenMediaAsync(
        string videoId,
        YouTubeMediaKind kind,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);
        cancellationToken.ThrowIfCancellationRequested();

        var cached = store.TryOpen(videoId, kind);
        if (cached is null)
        {
            return Task.FromResult<YouTubeCachedMedia?>(null);
        }

        return Task.FromResult<YouTubeCachedMedia?>(
            new YouTubeCachedMedia(
                cached.Stream,
                cached.Length,
                YouTubeCachePaths.ContentType(kind, cached.Container),
                YouTubeCachePaths.FileName(kind, cached.Container)
            )
        );
    }

    public async Task ResetOnStartupAsync(CancellationToken cancellationToken = default)
    {
        var count = await repository.ResetToEvictedAsync(
            timeProvider.GetUtcNow(),
            cancellationToken
        );
        store.Clear();

        logger.LogInformation(
            "YouTube media cache reset: {Count} entries marked Evicted, memory cleared",
            count
        );
    }

    private YouTubeCacheInfo Map(YouTubeMediaCacheEntry entry)
    {
        var videoReady = entry.VideoStatus == YouTubeMediaCacheStatus.Ready;
        var audioReady = entry.AudioStatus == YouTubeMediaCacheStatus.Ready;

        var kind = videoReady ? YouTubeMediaKind.Video : YouTubeMediaKind.Audio;
        var container =
            kind == YouTubeMediaKind.Video ? entry.VideoContainer : entry.AudioContainer;
        var mediaUrl =
            videoReady || audioReady
                ? YouTubeCachePaths.MediaUrl(
                    options.Value.PublicPathPrefix,
                    entry.VideoId,
                    kind,
                    container
                )
                : string.Empty;

        return new YouTubeCacheInfo(
            entry.VideoId,
            OverallStatus(entry).ToString().ToLowerInvariant(),
            mediaUrl,
            videoReady || audioReady ? YouTubeCachePaths.KindName(kind) : string.Empty,
            entry.Title,
            entry.DurationSeconds,
            entry.ArtworkUrl,
            entry.AudioStatus.ToString().ToLowerInvariant(),
            entry.VideoStatus.ToString().ToLowerInvariant(),
            entry.FailureReason
        );
    }

    private static YouTubeMediaCacheStatus OverallStatus(YouTubeMediaCacheEntry entry)
    {
        if (
            entry.AudioStatus == YouTubeMediaCacheStatus.Failed
            || entry.VideoStatus == YouTubeMediaCacheStatus.Failed
        )
        {
            return YouTubeMediaCacheStatus.Failed;
        }

        if (entry.AudioStatus == YouTubeMediaCacheStatus.Ready)
        {
            return
                entry.VideoStatus is YouTubeMediaCacheStatus.Ready or YouTubeMediaCacheStatus.None
                ? YouTubeMediaCacheStatus.Ready
                : entry.VideoStatus;
        }

        if (entry.AudioStatus is YouTubeMediaCacheStatus.Queued)
        {
            return YouTubeMediaCacheStatus.Queued;
        }

        if (entry.AudioStatus is YouTubeMediaCacheStatus.Downloading)
        {
            return YouTubeMediaCacheStatus.Downloading;
        }

        return entry.VideoStatus != YouTubeMediaCacheStatus.None
            ? entry.VideoStatus
            : YouTubeMediaCacheStatus.Evicted;
    }

    private static bool IsMissing(YouTubeMediaCacheStatus status) =>
        status
            is YouTubeMediaCacheStatus.None
                or YouTubeMediaCacheStatus.Failed
                or YouTubeMediaCacheStatus.Evicted;

    /// <summary>
    /// Понижает <c>Ready</c> до <c>Evicted</c>, если файла в памяти больше нет.
    /// Возвращает <c>true</c>, если запись изменилась.
    /// </summary>
    private bool ReconcileWithMemory(YouTubeMediaCacheEntry entry)
    {
        var changed = false;

        if (
            entry.AudioStatus == YouTubeMediaCacheStatus.Ready
            && !store.Contains(entry.VideoId, YouTubeMediaKind.Audio)
        )
        {
            entry.AudioStatus = YouTubeMediaCacheStatus.Evicted;
            changed = true;
        }

        if (
            entry.VideoStatus == YouTubeMediaCacheStatus.Ready
            && !store.Contains(entry.VideoId, YouTubeMediaKind.Video)
        )
        {
            entry.VideoStatus = YouTubeMediaCacheStatus.Evicted;
            changed = true;
        }

        return changed;
    }
}
