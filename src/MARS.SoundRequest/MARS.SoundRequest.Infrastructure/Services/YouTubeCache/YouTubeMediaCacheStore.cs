using MARS.Shared.Constants.SoundRequest;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using Microsoft.Extensions.Options;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>
/// Потокобезопасное хранилище медиа YouTube в managed-куче с LRU-вытеснением
/// треков целиком по байтовому лимиту и защитой окна активной очереди.
/// </summary>
public sealed class YouTubeMediaCacheStore
{
    private readonly Lock _sync = new();
    private readonly Dictionary<YouTubeCacheKey, Entry> _entries = new();
    private readonly IOptionsMonitor<YouTubeCacheOptions>? _options;
    private readonly long _ramMaxBytes;
    private HashSet<string> _protectedVideoIds = new(StringComparer.Ordinal);
    private long _totalBytes;
    private long _accessSequence;

    public YouTubeMediaCacheStore()
        : this(
            YouTubeCacheOptionsConstants.DefaultRamSizeMb * YouTubeCacheOptionsConstants.Megabyte
        ) { }

    public YouTubeMediaCacheStore(YouTubeCacheOptions options)
        : this(
            options?.ResolveRamMaxBytes()
                ?? YouTubeCacheOptionsConstants.DefaultRamSizeMb
                    * YouTubeCacheOptionsConstants.Megabyte
        ) { }

    public YouTubeMediaCacheStore(long ramMaxBytes)
    {
        _ramMaxBytes = Math.Max(1, ramMaxBytes);
    }

    public YouTubeMediaCacheStore(IOptionsMonitor<YouTubeCacheOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    /// <summary>
    /// Действующий лимит RAM: из монитора опций, если он передан. Читается при
    /// каждом вытеснении, поэтому изменённое переопределение действует без
    /// перезапуска.
    /// </summary>
    public long RamMaxBytes =>
        _options is null ? _ramMaxBytes : Math.Max(1, _options.CurrentValue.ResolveRamMaxBytes());

    public long TotalBytes
    {
        get
        {
            lock (_sync)
            {
                return _totalBytes;
            }
        }
    }

    public IReadOnlyList<string> Write(
        string videoId,
        YouTubeMediaKind kind,
        ChunkedBuffer buffer,
        string? formatId,
        string? container = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);
        ArgumentNullException.ThrowIfNull(buffer);

        lock (_sync)
        {
            var key = new YouTubeCacheKey(videoId, kind);

            if (_entries.TryGetValue(key, out var previous))
            {
                _totalBytes -= previous.Buffer.Length;
                _entries.Remove(key);
            }

            _entries[key] = new Entry(buffer, formatId, container, ++_accessSequence);
            _totalBytes += buffer.Length;
            return EvictToFit(videoId);
        }
    }

    public YouTubeCacheReadResult? TryOpen(string videoId, YouTubeMediaKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        lock (_sync)
        {
            if (!_entries.TryGetValue(new YouTubeCacheKey(videoId, kind), out var entry))
            {
                return null;
            }

            entry.AccessOrder = ++_accessSequence;
            return new YouTubeCacheReadResult(
                new ChunkedBufferStream(entry.Buffer),
                entry.Buffer.Length,
                entry.FormatId,
                entry.Container
            );
        }
    }

    public bool Contains(string videoId, YouTubeMediaKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        lock (_sync)
        {
            return _entries.ContainsKey(new YouTubeCacheKey(videoId, kind));
        }
    }

    public bool TryGetMetadata(
        string videoId,
        YouTubeMediaKind kind,
        out string? formatId,
        out string? container
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        lock (_sync)
        {
            if (_entries.TryGetValue(new YouTubeCacheKey(videoId, kind), out var entry))
            {
                formatId = entry.FormatId;
                container = entry.Container;
                return true;
            }

            formatId = null;
            container = null;
            return false;
        }
    }

    public void SetProtectedVideoIds(IReadOnlySet<string> videoIds)
    {
        ArgumentNullException.ThrowIfNull(videoIds);

        lock (_sync)
        {
            _protectedVideoIds = new HashSet<string>(videoIds, StringComparer.Ordinal);
        }
    }

    public void Remove(string videoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        lock (_sync)
        {
            RemoveTrackCore(videoId);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _entries.Clear();
            _totalBytes = 0;
        }
    }

    private IReadOnlyList<string> EvictToFit(string currentVideoId)
    {
        var evicted = new List<string>();

        while (_totalBytes > RamMaxBytes)
        {
            var oldest = _entries
                .GroupBy(pair => pair.Key.VideoId, StringComparer.Ordinal)
                .Where(group =>
                    !string.Equals(group.Key, currentVideoId, StringComparison.Ordinal)
                    && !_protectedVideoIds.Contains(group.Key)
                )
                .Select(group => new
                {
                    VideoId = group.Key,
                    AccessOrder = group.Max(pair => pair.Value.AccessOrder),
                })
                .OrderBy(candidate => candidate.AccessOrder)
                .ThenBy(candidate => candidate.VideoId, StringComparer.Ordinal)
                .FirstOrDefault();

            if (oldest is null)
            {
                break;
            }

            RemoveTrackCore(oldest.VideoId);
            evicted.Add(oldest.VideoId);
        }

        return evicted;
    }

    private void RemoveTrackCore(string videoId)
    {
        RemoveCore(new YouTubeCacheKey(videoId, YouTubeMediaKind.Audio));
        RemoveCore(new YouTubeCacheKey(videoId, YouTubeMediaKind.Video));
    }

    private void RemoveCore(YouTubeCacheKey key)
    {
        if (_entries.Remove(key, out var entry))
        {
            _totalBytes -= entry.Buffer.Length;
        }
    }

    private sealed class Entry(
        ChunkedBuffer buffer,
        string? formatId,
        string? container,
        long accessOrder
    )
    {
        public ChunkedBuffer Buffer { get; } = buffer;

        public string? FormatId { get; } = formatId;

        public string? Container { get; } = container;

        public long AccessOrder { get; set; } = accessOrder;
    }
}
