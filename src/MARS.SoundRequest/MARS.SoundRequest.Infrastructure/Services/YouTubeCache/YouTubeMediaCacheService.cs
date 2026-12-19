using System.Collections.Concurrent;
using System.Threading.Channels;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using Microsoft.Extensions.Options;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>Локальный кеш YouTube: статусы, RAM и чтение из PostgreSQL.</summary>
public sealed class YouTubeMediaCacheService(
    YouTubeCacheRepository repository,
    YouTubeMediaCacheStore store,
    IOptions<YouTubeCacheOptions> options
) : IYouTubeMediaCache
{
    private readonly ConcurrentDictionary<YouTubeCacheKey, KindState> _states = new();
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

        foreach (var row in rows)
        {
            MarkReady(videoId, row.Kind, row.Container, row.FormatId);
        }

        if (rows.All(row => row.Kind != YouTubeMediaKind.Audio))
        {
            EnsureQueued(videoId, YouTubeMediaKind.Audio);
        }

        if (wantVideo && rows.All(row => row.Kind != YouTubeMediaKind.Video))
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

        foreach (var row in rows)
        {
            MarkReady(videoId, row.Kind, row.Container, row.FormatId);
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
        if (cached is null)
        {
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

            store.Write(videoId, kind, buffer, row.FormatId, row.Container);
            cached = store.TryOpen(videoId, kind);
            if (cached is null)
            {
                return null;
            }
        }

        return new YouTubeCachedMedia(
            cached.Stream,
            cached.Length,
            YouTubeCachePaths.ContentType(kind, cached.Container),
            YouTubeCachePaths.FileName(kind, cached.Container)
        );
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
            static _ => new KindState(Statuses.Queued, null, null, null)
        );

        if (state.Status is Statuses.Failed or Statuses.Ready or Statuses.Downloading)
        {
            return;
        }

        _states[key] = state with { Status = Statuses.Queued, FailureReason = null };
    }

    internal void MarkDownloading(string videoId, YouTubeMediaKind kind)
    {
        _states[new YouTubeCacheKey(videoId, kind)] = new KindState(
            Statuses.Downloading,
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
        _states[key] = new KindState(Statuses.Ready, null, container, formatId);

        return previous != Statuses.Ready;
    }

    internal void MarkFailed(string videoId, YouTubeMediaKind kind, string reason)
    {
        _states[new YouTubeCacheKey(videoId, kind)] = new KindState(
            Statuses.Failed,
            reason,
            null,
            null
        );
    }

    internal bool IsFailed(string videoId, YouTubeMediaKind kind) =>
        _states.TryGetValue(new YouTubeCacheKey(videoId, kind), out var state)
        && state.Status == Statuses.Failed;

    internal void RemoveState(string videoId)
    {
        _states.TryRemove(new YouTubeCacheKey(videoId, YouTubeMediaKind.Audio), out _);
        _states.TryRemove(new YouTubeCacheKey(videoId, YouTubeMediaKind.Video), out _);
    }

    internal void PruneStates(IReadOnlySet<string> keepVideoIds)
    {
        foreach (var key in _states.Keys)
        {
            if (!keepVideoIds.Contains(key.VideoId))
            {
                _states.TryRemove(key, out _);
            }
        }
    }

    internal IReadOnlySet<string> GetKnownVideoIds() =>
        _states.Keys.Select(key => key.VideoId).ToHashSet(StringComparer.Ordinal);

    internal YouTubeCacheInfo Map(string videoId)
    {
        var audio = GetState(videoId, YouTubeMediaKind.Audio);
        var video = GetState(videoId, YouTubeMediaKind.Video);
        var audioStatus = audio.Status;
        var videoStatus = video.Status;
        var overall = OverallStatus(audioStatus, videoStatus);
        var videoReady = videoStatus == Statuses.Ready;
        var audioReady = audioStatus == Statuses.Ready;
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

    private KindState GetState(string videoId, YouTubeMediaKind kind) =>
        _states.TryGetValue(new YouTubeCacheKey(videoId, kind), out var state)
            ? state
            : new KindState(Statuses.None, null, null, null);

    private static string OverallStatus(string audioStatus, string videoStatus)
    {
        if (audioStatus == Statuses.Failed || videoStatus == Statuses.Failed)
        {
            return Statuses.Failed;
        }

        if (audioStatus == Statuses.Ready)
        {
            return videoStatus is Statuses.Ready or Statuses.None or Statuses.Evicted
                ? Statuses.Ready
                : videoStatus;
        }

        if (audioStatus == Statuses.Queued)
        {
            return Statuses.Queued;
        }

        if (audioStatus == Statuses.Downloading)
        {
            return Statuses.Downloading;
        }

        return videoStatus != Statuses.None ? videoStatus : Statuses.None;
    }

    private sealed record KindState(
        string Status,
        string? FailureReason,
        string? Container,
        string? FormatId
    );

    private static class Statuses
    {
        public const string None = "none";
        public const string Queued = "queued";
        public const string Downloading = "downloading";
        public const string Ready = "ready";
        public const string Failed = "failed";
        public const string Evicted = "evicted";
    }
}
