using System.Collections.Concurrent;
using System.Threading.Channels;
using MARS.Shared.Constants.SoundRequest;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using Microsoft.Extensions.Options;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>Локальный кеш YouTube: статусы, RAM и чтение из PostgreSQL.</summary>
public sealed class YouTubeMediaCacheService(
    YouTubeCacheRepository repository,
    YouTubeMediaCacheStore store,
    IOptions<YouTubeCacheOptions> options,
    YouTubeCacheRelay? relay = null
) : IYouTubeMediaCache
{
    private static readonly TimeSpan DbTouchThrottle = TimeSpan.FromSeconds(30);
    private static readonly YouTubeMediaKind[] Kinds =
    [
        YouTubeMediaKind.Audio,
        YouTubeMediaKind.Video,
    ];

    private readonly YouTubeCacheRelay _relay = relay ?? new YouTubeCacheRelay();
    private readonly ConcurrentDictionary<YouTubeCacheKey, KindState> _states = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastDbTouch = new(
        StringComparer.Ordinal
    );
    private readonly Channel<bool> _reconcile = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.DropWrite,
        }
    );

    public async Task<YouTubeCacheInfo> EnsureAsync(
        string videoId,
        string url,
        bool wantVideo,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        var rows = await repository.GetByVideoAsync(videoId, cancellationToken);
        ApplyAvailable(videoId, rows);

        if (!IsAvailable(rows, videoId, YouTubeMediaKind.Audio))
        {
            EnsureQueued(videoId, YouTubeMediaKind.Audio);
        }

        if (wantVideo && !IsAvailable(rows, videoId, YouTubeMediaKind.Video))
        {
            EnsureQueued(videoId, YouTubeMediaKind.Video);
        }

        RequestReconcile();

        return Map(videoId);
    }

    public async Task<YouTubeCacheInfo?> GetStatusAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        var rows = await repository.GetByVideoAsync(videoId, cancellationToken);
        ApplyAvailable(videoId, rows);

        var audioAvailable = IsAvailable(rows, videoId, YouTubeMediaKind.Audio);
        var videoAvailable = IsAvailable(rows, videoId, YouTubeMediaKind.Video);
        if (!audioAvailable && !videoAvailable && !HasActiveState(videoId))
        {
            RemoveState(videoId);
            return null;
        }

        var hasState =
            _states.ContainsKey(new YouTubeCacheKey(videoId, YouTubeMediaKind.Audio))
            || _states.ContainsKey(new YouTubeCacheKey(videoId, YouTubeMediaKind.Video));

        return rows.Count == 0 && !hasState ? null : Map(videoId);
    }

    public async Task<YouTubeCachedMedia?> OpenMediaAsync(
        string videoId,
        YouTubeMediaKind kind,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);
        cancellationToken.ThrowIfCancellationRequested();

        var cached = store.TryOpen(videoId, kind);
        if (cached is not null)
        {
            await TouchFromRamAsync(videoId, cancellationToken);
            return CreateCachedMedia(kind, cached);
        }

        var rows = await repository.GetByVideoAsync(videoId, cancellationToken);
        var row = rows.FirstOrDefault(candidate => candidate.Kind == kind);
        if (row is null)
        {
            return null;
        }

        var buffer = await repository.ReadBufferAsync(
            videoId,
            kind,
            Math.Max(1, options.Value.ChunkSizeBytes),
            cancellationToken
        );
        if (buffer is null)
        {
            return null;
        }

        await repository.TouchLastAccessAsync(videoId, cancellationToken);
        _lastDbTouch[videoId] = DateTimeOffset.UtcNow;

        var evicted = store.Write(videoId, kind, buffer, row.FormatId, row.Container);
        if (evicted.Count > 0)
        {
            await HandleEvictedAsync(evicted, cancellationToken);
        }

        cached = store.TryOpen(videoId, kind);
        if (cached is null)
        {
            return null;
        }

        return CreateCachedMedia(kind, cached);
    }

    public void RequestReconcile() => _reconcile.Writer.TryWrite(true);

    internal async Task WaitForReconcileAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);

        try
        {
            await _reconcile.Reader.WaitToReadAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Плановый пересчёт окна по таймауту.
        }

        while (_reconcile.Reader.TryRead(out _)) { }
    }

    internal void EnsureQueued(string videoId, YouTubeMediaKind kind)
    {
        var key = new YouTubeCacheKey(videoId, kind);
        var state = _states.GetOrAdd(
            key,
            static _ => new KindState(StatusesConstants.Queued, null, null, null)
        );

        if (
            state.Status
            is StatusesConstants.Failed
                or StatusesConstants.Ready
                or StatusesConstants.Downloading
        )
        {
            return;
        }

        _states[key] = state with { Status = StatusesConstants.Queued, FailureReason = null };
    }

    internal void MarkDownloading(string videoId, YouTubeMediaKind kind)
    {
        _states[new YouTubeCacheKey(videoId, kind)] = new KindState(
            StatusesConstants.Downloading,
            null,
            null,
            null
        );
    }

    internal bool MarkReady(
        string videoId,
        YouTubeMediaKind kind,
        string? container,
        string? formatId
    )
    {
        var key = new YouTubeCacheKey(videoId, kind);
        var previous = _states.TryGetValue(key, out var existing) ? existing.Status : null;
        _states[key] = new KindState(StatusesConstants.Ready, null, container, formatId);

        return previous != StatusesConstants.Ready;
    }

    internal void MarkFailed(string videoId, YouTubeMediaKind kind, string reason)
    {
        _states[new YouTubeCacheKey(videoId, kind)] = new KindState(
            StatusesConstants.Failed,
            reason,
            null,
            null
        );
    }

    internal bool IsFailed(string videoId, YouTubeMediaKind kind) =>
        _states.TryGetValue(new YouTubeCacheKey(videoId, kind), out var state)
        && state.Status == StatusesConstants.Failed;

    internal void RemoveState(string videoId)
    {
        _states.TryRemove(new YouTubeCacheKey(videoId, YouTubeMediaKind.Audio), out _);
        _states.TryRemove(new YouTubeCacheKey(videoId, YouTubeMediaKind.Video), out _);
        _lastDbTouch.TryRemove(videoId, out _);
    }

    /// <summary>
    /// Убирает lifecycle-состояния треков вне активного окна, не трогая медиа и
    /// не отправляя уведомлений. Кешированные данные восстанавливаются из БД/RAM
    /// при следующем Ensure/GetStatus/ApplyAvailable.
    /// </summary>
    internal void PruneStates(IReadOnlySet<string> keepVideoIds)
    {
        ArgumentNullException.ThrowIfNull(keepVideoIds);

        foreach (var key in _states.Keys)
        {
            if (!keepVideoIds.Contains(key.VideoId))
            {
                _states.TryRemove(key, out _);
            }
        }

        foreach (var videoId in _lastDbTouch.Keys)
        {
            if (!keepVideoIds.Contains(videoId))
            {
                _lastDbTouch.TryRemove(videoId, out _);
            }
        }
    }

    /// <summary>Пересчитывает доступность вытесненных треков по RAM и БД.</summary>
    public async Task HandleEvictedAsync(
        IReadOnlyCollection<string> videoIds,
        CancellationToken cancellationToken = default
    )
    {
        foreach (var videoId in videoIds.Distinct(StringComparer.Ordinal))
        {
            var rows = await repository.GetByVideoAsync(videoId, cancellationToken);
            var changed = false;
            foreach (var kind in Kinds)
            {
                changed |= SyncAvailability(videoId, kind, rows);
            }

            var audioAvailable = IsAvailable(rows, videoId, YouTubeMediaKind.Audio);
            var videoAvailable = IsAvailable(rows, videoId, YouTubeMediaKind.Video);
            if (!audioAvailable && !videoAvailable)
            {
                RemoveState(videoId);
                await _relay.NotifyRemovedAsync(videoId);
                continue;
            }

            if (!changed)
            {
                continue;
            }

            var videoState = GetState(videoId, YouTubeMediaKind.Video);
            var audioState = GetState(videoId, YouTubeMediaKind.Audio);
            YouTubeMediaKind? selectedKind = null;
            string? container = null;
            if (videoState.Status == StatusesConstants.Ready)
            {
                selectedKind = YouTubeMediaKind.Video;
                container = videoState.Container;
            }
            else if (audioState.Status == StatusesConstants.Ready)
            {
                selectedKind = YouTubeMediaKind.Audio;
                container = audioState.Container;
            }

            if (selectedKind is { } availableKind)
            {
                await _relay.NotifyCompletedAsync(
                    new YouTubeCacheCompletion(
                        videoId,
                        availableKind,
                        true,
                        YouTubeCachePaths.MediaUrl(
                            options.Value.PublicPathPrefix,
                            videoId,
                            availableKind,
                            container
                        ),
                        null,
                        ReplacesReadyMedia: true
                    )
                );
            }
        }
    }

    internal YouTubeCacheInfo Map(string videoId)
    {
        var audio = GetState(videoId, YouTubeMediaKind.Audio);
        var video = GetState(videoId, YouTubeMediaKind.Video);
        var audioStatus = audio.Status;
        var videoStatus = video.Status;
        var overall = OverallStatus(audioStatus, videoStatus);
        var videoReady = videoStatus == StatusesConstants.Ready;
        var audioReady = audioStatus == StatusesConstants.Ready;
        var kind = videoReady ? YouTubeMediaKind.Video : YouTubeMediaKind.Audio;
        var container = videoReady ? video.Container : audio.Container;
        var mediaUrl =
            videoReady || audioReady
                ? YouTubeCachePaths.MediaUrl(
                    options.Value.PublicPathPrefix,
                    videoId,
                    kind,
                    container
                )
                : string.Empty;

        return new YouTubeCacheInfo(
            videoId,
            overall,
            mediaUrl,
            videoReady || audioReady ? YouTubeCachePaths.KindName(kind) : string.Empty,
            audioStatus,
            videoStatus,
            video.FailureReason ?? audio.FailureReason
        );
    }

    private async Task TouchFromRamAsync(string videoId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (
            _lastDbTouch.TryGetValue(videoId, out var lastTouch)
            && now - lastTouch < DbTouchThrottle
        )
        {
            return;
        }

        await repository.TouchLastAccessAsync(videoId, cancellationToken);
        _lastDbTouch[videoId] = now;
    }

    private void ApplyAvailable(string videoId, IReadOnlyList<YouTubeCacheMediaRecord> rows)
    {
        foreach (var row in rows)
        {
            MarkReady(videoId, row.Kind, row.Container, row.FormatId);
        }

        foreach (var kind in Kinds)
        {
            if (rows.Any(row => row.Kind == kind))
            {
                continue;
            }

            if (store.TryGetMetadata(videoId, kind, out var formatId, out var container))
            {
                MarkReady(videoId, kind, container, formatId);
            }
            else if (
                _states.TryGetValue(new YouTubeCacheKey(videoId, kind), out var state)
                && state.Status == StatusesConstants.Ready
            )
            {
                _states[new YouTubeCacheKey(videoId, kind)] = state with
                {
                    Status = StatusesConstants.Evicted,
                    Container = null,
                    FormatId = null,
                };
            }
        }
    }

    private bool SyncAvailability(
        string videoId,
        YouTubeMediaKind kind,
        IReadOnlyList<YouTubeCacheMediaRecord> rows
    )
    {
        var row = rows.FirstOrDefault(candidate => candidate.Kind == kind);
        string? formatId = null;
        string? container = null;
        var available = false;
        if (row is not null)
        {
            available = true;
            formatId = row.FormatId;
            container = row.Container;
        }
        else if (store.TryGetMetadata(videoId, kind, out var ramFormatId, out var ramContainer))
        {
            available = true;
            formatId = ramFormatId;
            container = ramContainer;
        }

        var key = new YouTubeCacheKey(videoId, kind);
        if (available)
        {
            var previous = _states.TryGetValue(key, out var existing) ? existing.Status : null;
            _states[key] = new KindState(StatusesConstants.Ready, null, container, formatId);
            return previous != StatusesConstants.Ready;
        }

        if (_states.TryGetValue(key, out var state) && state.Status == StatusesConstants.Ready)
        {
            _states[key] = state with
            {
                Status = StatusesConstants.Evicted,
                Container = null,
                FormatId = null,
            };
            return true;
        }

        return false;
    }

    private bool IsAvailable(
        IReadOnlyList<YouTubeCacheMediaRecord> rows,
        string videoId,
        YouTubeMediaKind kind
    ) => rows.Any(row => row.Kind == kind) || store.TryGetMetadata(videoId, kind, out _, out _);

    private bool HasActiveState(string videoId) =>
        Kinds.Any(kind =>
            _states.TryGetValue(new YouTubeCacheKey(videoId, kind), out var state)
            && state.Status
                is StatusesConstants.Queued
                    or StatusesConstants.Downloading
                    or StatusesConstants.Failed
        );

    private KindState GetState(string videoId, YouTubeMediaKind kind) =>
        _states.TryGetValue(new YouTubeCacheKey(videoId, kind), out var state)
            ? state
            : new KindState(StatusesConstants.None, null, null, null);

    private static YouTubeCachedMedia CreateCachedMedia(
        YouTubeMediaKind kind,
        YouTubeCacheReadResult cached
    ) =>
        new(
            cached.Stream,
            cached.Length,
            YouTubeCachePaths.ContentType(kind, cached.Container),
            YouTubeCachePaths.FileName(kind, cached.Container)
        );

    private static string OverallStatus(string audioStatus, string videoStatus)
    {
        if (audioStatus == StatusesConstants.Failed || videoStatus == StatusesConstants.Failed)
        {
            return StatusesConstants.Failed;
        }

        if (audioStatus == StatusesConstants.Ready)
        {
            return
                videoStatus
                    is StatusesConstants.Ready
                        or StatusesConstants.None
                        or StatusesConstants.Evicted
                ? StatusesConstants.Ready
                : videoStatus;
        }

        if (audioStatus == StatusesConstants.Queued)
        {
            return StatusesConstants.Queued;
        }

        if (audioStatus == StatusesConstants.Downloading)
        {
            return StatusesConstants.Downloading;
        }

        return videoStatus != StatusesConstants.None ? videoStatus : StatusesConstants.None;
    }

    private sealed record KindState(
        string Status,
        string? FailureReason,
        string? Container,
        string? FormatId
    );

    private static class Statuses
    {
        private const string None = "none";
        private const string Queued = "queued";
        private const string Downloading = "downloading";
        private const string Ready = "ready";
        private const string Failed = "failed";
        private const string Evicted = "evicted";
    }
}
