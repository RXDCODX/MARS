using System.Text.RegularExpressions;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SoundTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>
/// Фоновый воркер кеша YouTube: текущий + 3 следующих трека прогреваются в БД,
/// текущий + следующий — в RAM; всё остальное живёт до заполнения байтовых
/// лимитов и вытесняется по LRU целиком по треку.
/// </summary>
public sealed partial class YouTubeCacheWindowWorker(
    IDbContextFactory<MediaDbContext> dbFactory,
    YouTubeCacheRepository repository,
    YouTubeMediaCacheStore store,
    YouTubeMediaCacheService cache,
    YouTubeCacheRelay relay,
    IYouTubeApi youTubeApi,
    IYtDlpMediaApi mediaApi,
    IOptions<YouTubeCacheOptions> options,
    IBusinessActivityLogger businessActivity,
    ILogger<YouTubeCacheWindowWorker> logger
) : BackgroundService
{
    private const string FallbackFailureReason = "Не удалось скачать медиа.";
    private const int MaxFailureReasonLength = 1000;
    private static readonly TimeSpan ReconcileInterval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReconcileAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "YouTube cache reconcile failed");
            }

            try
            {
                await cache.WaitForReconcileAsync(ReconcileInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    /// <summary>Один проход сверки окна: подрезка БД по лимиту, подъём RAM и прогрев.</summary>
    public async Task ReconcileAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await LoadWindowAsync(cancellationToken);
        var persistentIds = snapshot
            .Persistent.Select(item => item.CacheKey)
            .ToHashSet(StringComparer.Ordinal);
        store.SetProtectedVideoIds(persistentIds);
        cache.PruneStates(persistentIds);

        var evictedByLimit = await repository.TrimToLimitAsync(
            options.Value.ResolveDbMaxBytes(),
            persistentIds,
            cancellationToken
        );
        if (evictedByLimit.Count > 0)
        {
            await cache.HandleEvictedAsync(evictedByLimit, cancellationToken);
        }

        var allMedia = await repository.GetAllAsync(cancellationToken);
        var mediaByVideo = allMedia
            .Where(media => persistentIds.Contains(media.VideoId))
            .GroupBy(media => media.VideoId)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var readyEvents = await LoadReadyMediaAsync(snapshot, mediaByVideo, cancellationToken);

        foreach (var completion in readyEvents)
        {
            await relay.NotifyCompletedAsync(completion);
        }

        foreach (var item in snapshot.Persistent)
        {
            var rows = mediaByVideo.GetValueOrDefault(item.CacheKey) ?? [];
            var kinds = item.IsAudioOnly
                ? new[] { YouTubeMediaKind.Audio }
                : [YouTubeMediaKind.Audio, YouTubeMediaKind.Video];

            foreach (var kind in kinds)
            {
                if (
                    rows.Any(row => row.Kind == kind)
                    || store.Contains(item.CacheKey, kind)
                    || cache.IsFailed(item.CacheKey, kind)
                )
                {
                    continue;
                }

                if (!await IsTrackInWindowAsync(item.CacheKey, cancellationToken))
                {
                    cache.RequestReconcile();
                    return;
                }

                await DownloadKindAsync(
                    item,
                    kind,
                    snapshot.MemoryIds.Contains(item.CacheKey),
                    cancellationToken
                );
            }
        }
    }

    private async Task<List<YouTubeCacheCompletion>> LoadReadyMediaAsync(
        WindowSnapshot snapshot,
        Dictionary<string, List<YouTubeCacheMediaRecord>> mediaByVideo,
        CancellationToken cancellationToken
    )
    {
        var completions = new List<YouTubeCacheCompletion>();

        foreach (var item in snapshot.Persistent)
        {
            if (!mediaByVideo.TryGetValue(item.CacheKey, out var rows))
            {
                rows = [];
            }

            foreach (var row in rows.ToList())
            {
                if (
                    snapshot.MemoryIds.Contains(item.CacheKey)
                    && !store.Contains(item.CacheKey, row.Kind)
                )
                {
                    var buffer = await repository.ReadBufferAsync(
                        item.CacheKey,
                        row.Kind,
                        Math.Max(1, options.Value.ChunkSizeBytes),
                        cancellationToken
                    );

                    if (buffer is null)
                    {
                        await repository.DeleteVideoAsync(item.CacheKey, cancellationToken);
                        rows.Clear();
                        await cache.HandleEvictedAsync([item.CacheKey], cancellationToken);
                        break;
                    }

                    var evicted = store.Write(
                        item.CacheKey,
                        row.Kind,
                        buffer,
                        row.FormatId,
                        row.Container
                    );
                    if (evicted.Count > 0)
                    {
                        await cache.HandleEvictedAsync(evicted, cancellationToken);
                    }
                }

                var changed = cache.MarkReady(item.CacheKey, row.Kind, row.Container, row.FormatId);

                if (changed)
                {
                    completions.Add(
                        new YouTubeCacheCompletion(
                            item.CacheKey,
                            row.Kind,
                            true,
                            YouTubeCachePaths.MediaUrl(
                                options.Value.PublicPathPrefix,
                                item.CacheKey,
                                row.Kind,
                                row.Container
                            ),
                            null
                        )
                    );
                }
            }

            foreach (var kind in new[] { YouTubeMediaKind.Audio, YouTubeMediaKind.Video })
            {
                if (rows.Any(row => row.Kind == kind))
                {
                    continue;
                }

                if (!store.TryGetMetadata(item.CacheKey, kind, out var formatId, out var container))
                {
                    continue;
                }

                var changed = cache.MarkReady(item.CacheKey, kind, container, formatId);
                if (changed)
                {
                    completions.Add(
                        new YouTubeCacheCompletion(
                            item.CacheKey,
                            kind,
                            true,
                            YouTubeCachePaths.MediaUrl(
                                options.Value.PublicPathPrefix,
                                item.CacheKey,
                                kind,
                                container
                            ),
                            null
                        )
                    );
                }
            }
        }

        return completions;
    }

    private async Task DownloadKindAsync(
        WindowTrack track,
        YouTubeMediaKind kind,
        bool loadIntoMemory,
        CancellationToken cancellationToken
    )
    {
        var failureReason = FallbackFailureReason;
        var cacheKey = track.CacheKey;

        for (var attempt = 0; attempt <= options.Value.RetryCount; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cache.MarkDownloading(cacheKey, kind);

            var workDirectory = ResolveWorkDirectory();
            Directory.CreateDirectory(workDirectory);
            var tempPath = Path.Combine(
                workDirectory,
                $"mediacache-{cacheKey}-{YouTubeCachePaths.KindName(kind)}-{Guid.NewGuid():N}.download"
            );

            try
            {
                var downloaded = await DownloadMediaAsync(
                    track,
                    kind,
                    tempPath,
                    attempt,
                    cancellationToken
                );

                if (!await IsTrackInWindowAsync(cacheKey, cancellationToken))
                {
                    cache.RemoveState(cacheKey);
                    return;
                }

                ChunkedBuffer? buffer = null;
                if (loadIntoMemory)
                {
                    buffer = await ReadFileAsync(tempPath, cancellationToken);
                }

                var currentProtectedVideoIds = await LoadProtectedVideoIdsAsync(cancellationToken);
                if (!currentProtectedVideoIds.Contains(cacheKey))
                {
                    cache.RemoveState(cacheKey);
                    return;
                }

                store.SetProtectedVideoIds(currentProtectedVideoIds);
                var evictedFromDb = await repository.SaveAsync(
                    cacheKey,
                    kind,
                    downloaded.Container,
                    downloaded.FormatId,
                    tempPath,
                    Math.Max(1, options.Value.ChunkSizeBytes),
                    options.Value.ResolveDbMaxBytes(),
                    currentProtectedVideoIds,
                    cancellationToken
                );
                if (evictedFromDb.Count > 0)
                {
                    await cache.HandleEvictedAsync(evictedFromDb, cancellationToken);
                }

                if (buffer is not null)
                {
                    var evictedFromRam = store.Write(
                        cacheKey,
                        kind,
                        buffer,
                        downloaded.FormatId,
                        downloaded.Container
                    );
                    if (evictedFromRam.Count > 0)
                    {
                        await cache.HandleEvictedAsync(evictedFromRam, cancellationToken);
                    }
                }

                cache.MarkReady(cacheKey, kind, downloaded.Container, downloaded.FormatId);
                await relay.NotifyCompletedAsync(
                    new YouTubeCacheCompletion(
                        cacheKey,
                        kind,
                        true,
                        YouTubeCachePaths.MediaUrl(
                            options.Value.PublicPathPrefix,
                            cacheKey,
                            kind,
                            downloaded.Container
                        ),
                        null
                    )
                );

                var platform = track.Platform;
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "youtube-cache",
                        Action = "prefetched",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "service",
                        ActorDisplayName = "MARS.SoundRequest",
                        Platform = platform,
                        SubjectType = track.SubjectType,
                        SubjectId = cacheKey,
                        Summary = $"медиа ({YouTubeCachePaths.KindName(kind)}) загружено в кэш",
                    }
                );

                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                failureReason = Sanitize(exception.Message);
                logger.LogWarning(
                    exception,
                    "Media cache download {Kind} for {CacheKey} failed (attempt {Attempt} of {Total})",
                    YouTubeCachePaths.KindName(kind),
                    cacheKey,
                    attempt + 1,
                    options.Value.RetryCount + 1
                );

                if (attempt < options.Value.RetryCount)
                {
                    await Task.Delay(BackoffDelay(attempt), cancellationToken);
                }
            }
            finally
            {
                TryDelete(tempPath);
            }
        }

        cache.MarkFailed(cacheKey, kind, failureReason);
        await relay.NotifyCompletedAsync(
            new YouTubeCacheCompletion(cacheKey, kind, false, null, failureReason)
        );

        var failedActivity = new BusinessActivity
        {
            Category = "youtube-cache",
            Action = "prefetch-failed",
            Outcome = BusinessActivityOutcome.Failed,
            Level = BusinessActivityLevel.Error,
            ActorType = "service",
            ActorDisplayName = "MARS.SoundRequest",
            Platform = track.Platform,
            SubjectType = track.SubjectType,
            SubjectId = cacheKey,
            Summary =
                $"не удалось загрузить медиа ({YouTubeCachePaths.KindName(kind)}) в кэш: {failureReason}",
        };
        businessActivity.Log(failedActivity);
    }

    private async Task<DownloadedMedia> DownloadMediaAsync(
        WindowTrack track,
        YouTubeMediaKind kind,
        string tempPath,
        int attempt,
        CancellationToken cancellationToken
    )
    {
        if (track.IsAudioOnly)
        {
            if (kind != YouTubeMediaKind.Audio)
            {
                throw new InvalidOperationException(
                    track.IsYandexMusic
                        ? "Для Яндекс.Музыки кешируется только аудио."
                        : "Для SoundCloud кешируется только аудио."
                );
            }

            var downloaded = await mediaApi.DownloadAudioAsync(
                track.Url,
                tempPath,
                cancellationToken
            );

            return new DownloadedMedia(
                downloaded.FormatId,
                YouTubeCachePaths.NormalizeContainer(downloaded.Container) ?? "m4a"
            );
        }

        if (kind == YouTubeMediaKind.Video)
        {
            var stream = await SelectVideoStreamAsync(
                track.YouTubeVideoId,
                attempt,
                cancellationToken
            );
            var downloadedContainer = await youTubeApi.DownloadVideoAsync(
                track.YouTubeVideoId,
                stream,
                tempPath,
                cancellationToken
            );
            var container =
                YouTubeCachePaths.NormalizeContainer(downloadedContainer)
                ?? YouTubeCachePaths.NormalizeContainer(stream.Container);

            return new DownloadedMedia(stream.FormatId, container);
        }

        var audioStream = await SelectAudioStreamAsync(track.YouTubeVideoId, cancellationToken);
        await youTubeApi.DownloadAsync(
            track.YouTubeVideoId,
            audioStream,
            tempPath,
            cancellationToken
        );

        return new DownloadedMedia(
            audioStream.FormatId,
            YouTubeCachePaths.NormalizeContainer(audioStream.Container)
        );
    }

    private async Task<YouTubeAudioStream> SelectAudioStreamAsync(
        string videoId,
        CancellationToken cancellationToken
    )
    {
        var streams = await youTubeApi.GetAudioStreamsAsync(videoId, cancellationToken);

        var best =
            streams
                .Where(stream => YouTubeCachePaths.NormalizeContainer(stream.Container) == "m4a")
                .OrderByDescending(stream => stream.BitsPerSecond)
                .ThenByDescending(stream => stream.IsAudioOnly)
                .FirstOrDefault()
            ?? streams
                .OrderByDescending(stream => stream.BitsPerSecond)
                .ThenByDescending(stream => stream.IsAudioOnly)
                .FirstOrDefault();

        return best
            ?? throw new InvalidOperationException("YouTube не вернул аудиопотоки для ролика.");
    }

    private async Task<YouTubeVideoStream> SelectVideoStreamAsync(
        string videoId,
        int attempt,
        CancellationToken cancellationToken
    )
    {
        var streams = await youTubeApi.GetVideoStreamsAsync(videoId, cancellationToken);
        var candidates = BuildVideoCandidates(streams, options.Value.VideoMaxHeight);

        return SelectVideoCandidate(candidates, attempt)
            ?? throw new InvalidOperationException("YouTube не вернул видеопотоки для ролика.");
    }

    internal static IReadOnlyList<YouTubeVideoStream> BuildVideoCandidates(
        IEnumerable<YouTubeVideoStream> streams,
        int maxHeight
    )
    {
        var all = streams.ToList();
        var withinLimit = OrderVideoStreams(
                all.Where(stream =>
                    stream.Height > 0 && (maxHeight <= 0 || stream.Height <= maxHeight)
                )
            )
            .DistinctBy(stream => stream.Height)
            .ToList();

        if (withinLimit.Count > 0 || maxHeight <= 0)
        {
            return withinLimit;
        }

        // Прежний fallback: подходящих по высоте нет — берём лучшие без лимита.
        return OrderVideoStreams(all).DistinctBy(stream => stream.Height).ToList();
    }

    internal static YouTubeVideoStream? SelectVideoCandidate(
        IReadOnlyList<YouTubeVideoStream> candidates,
        int attempt
    ) => candidates.Count == 0 ? null : candidates[Math.Clamp(attempt, 0, candidates.Count - 1)];

    private static IOrderedEnumerable<YouTubeVideoStream> OrderVideoStreams(
        IEnumerable<YouTubeVideoStream> streams
    ) =>
        streams
            .OrderByDescending(stream => stream.Height)
            .ThenByDescending(stream => stream.HasAudio)
            .ThenByDescending(stream => stream.BitsPerSecond)
            .ThenBy(stream => stream.FormatId, StringComparer.Ordinal);

    private async Task<ChunkedBuffer> ReadFileAsync(
        string path,
        CancellationToken cancellationToken
    )
    {
        var chunkSize = Math.Max(1, options.Value.ChunkSizeBytes);
        var buffer = new ChunkedBuffer(chunkSize);
        var readBuffer = new byte[chunkSize];

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true
        );

        while (true)
        {
            var read = await stream.ReadAsync(readBuffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            buffer.Append(readBuffer.AsSpan(0, read));
        }

        buffer.Complete();

        return buffer;
    }

    private async Task<WindowSnapshot> LoadWindowAsync(CancellationToken cancellationToken)
    {
        var items = await LoadQueueWindowItemsAsync(cancellationToken);

        var persistent = new List<WindowTrack>();
        var memoryIds = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < items.Count; index++)
        {
            var track = items[index].Track;
            if (
                track is null
                || !MediaCacheIdentity.TryGetCacheTarget(
                    track,
                    out var cacheKey,
                    out var sourceUrl,
                    out var isAudioOnly
                )
            )
            {
                continue;
            }

            if (index < Math.Max(0, options.Value.MemoryWindowTracks))
            {
                memoryIds.Add(cacheKey);
            }

            if (seen.Add(cacheKey))
            {
                persistent.Add(
                    new WindowTrack(
                        cacheKey,
                        sourceUrl,
                        MediaCacheIdentity.IsSoundCloudTrack(track),
                        MediaCacheIdentity.IsYandexMusicTrack(track),
                        MediaCacheIdentity.IsSpotifyTrack(track),
                        YouTubeVideoId.TryExtract(sourceUrl, out var youtubeId)
                            ? youtubeId
                            : cacheKey
                    )
                );
            }
        }

        return new WindowSnapshot(persistent, memoryIds);
    }

    private async Task<List<QueueItem>> LoadQueueWindowItemsAsync(
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        return await db
            .QueueItems.AsNoTracking()
            .Include(item => item.Track)
            .Where(item => item.QueueOrder >= 0)
            .OrderBy(item => item.QueueOrder)
            .Take(Math.Max(1, options.Value.PersistentWindowTracks))
            .ToListAsync(cancellationToken);
    }

    private async Task<HashSet<string>> LoadProtectedVideoIdsAsync(
        CancellationToken cancellationToken
    )
    {
        var items = await LoadQueueWindowItemsAsync(cancellationToken);
        var protectedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (
                item.Track is not null
                && MediaCacheIdentity.TryGetCacheTarget(item.Track, out var cacheKey, out _, out _)
            )
            {
                protectedIds.Add(cacheKey);
            }
        }

        return protectedIds;
    }

    private async Task<bool> IsTrackInWindowAsync(
        string cacheKey,
        CancellationToken cancellationToken
    )
    {
        var protectedIds = await LoadProtectedVideoIdsAsync(cancellationToken);
        return protectedIds.Contains(cacheKey);
    }

    private string ResolveWorkDirectory() =>
        string.IsNullOrWhiteSpace(options.Value.WorkDirectory)
            ? Path.GetTempPath()
            : options.Value.WorkDirectory;

    private static TimeSpan BackoffDelay(int attempt) =>
        attempt == 0 ? TimeSpan.FromSeconds(2) : TimeSpan.FromSeconds(5);

    private static string Sanitize(string? message)
    {
        var text = string.IsNullOrWhiteSpace(message) ? FallbackFailureReason : message.Trim();
        text = CookiesArgument().Replace(text, "--cookies <cookies>");
        text = UrlInMessage().Replace(text, "<url>");
        text = Whitespace().Replace(text, " ").Trim();

        if (text.Length == 0)
        {
            text = FallbackFailureReason;
        }

        return text.Length <= MaxFailureReasonLength ? text : text[..MaxFailureReasonLength];
    }

    [GeneratedRegex(@"(?i)(?:https?|socks(?:4a?|5h?)?)://[^\s<>""'()\[\]{},;]+")]
    private static partial Regex UrlInMessage();

    [GeneratedRegex(@"(?i)--cookies(?:\s+|=)(?:""[^""]*""|'[^']*'|\S+)")]
    private static partial Regex CookiesArgument();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Файл уже удалён или занят; очистка best-effort.
        }
        catch (UnauthorizedAccessException)
        {
            // Нет прав на удаление; очистка best-effort.
        }
    }

    private sealed record WindowTrack(
        string CacheKey,
        string Url,
        bool IsSoundCloud,
        bool IsYandexMusic,
        bool IsSpotify,
        string YouTubeVideoId
    )
    {
        public bool IsAudioOnly => IsSoundCloud || IsYandexMusic;

        public string Platform =>
            IsYandexMusic ? "YandexMusic"
            : IsSpotify ? "Spotify"
            : IsSoundCloud ? "SoundCloud"
            : "YouTube";

        public string SubjectType =>
            IsYandexMusic ? "yandex-music-track"
            : IsSpotify ? "spotify-track"
            : IsSoundCloud ? "soundcloud-track"
            : "youtube-video";
    }

    private sealed record WindowSnapshot(List<WindowTrack> Persistent, HashSet<string> MemoryIds);

    private sealed record DownloadedMedia(string? FormatId, string? Container);
}
