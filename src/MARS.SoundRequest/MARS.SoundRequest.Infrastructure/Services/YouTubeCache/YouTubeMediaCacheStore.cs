using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>
/// Потокобезопасное хранилище медиа YouTube в managed-куче. Состав ограничен
/// окном «текущий + следующий» через <see cref="Prune" />.
/// </summary>
public sealed class YouTubeMediaCacheStore
{
    private readonly Lock _sync = new();
    private readonly Dictionary<YouTubeCacheKey, Entry> _entries = new();
    private long _totalBytes;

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

    public void Write(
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
            }

            _entries[key] = new Entry(buffer, formatId, container);
            _totalBytes += buffer.Length;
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

    public void Remove(string videoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        lock (_sync)
        {
            RemoveCore(new YouTubeCacheKey(videoId, YouTubeMediaKind.Audio));
            RemoveCore(new YouTubeCacheKey(videoId, YouTubeMediaKind.Video));
        }
    }

    /// <summary>Оставляет в памяти только ролики из переданного множества.</summary>
    public void Prune(IReadOnlySet<string> keepVideoIds)
    {
        lock (_sync)
        {
            var staleKeys = _entries
                .Keys.Where(key => !keepVideoIds.Contains(key.VideoId))
                .ToList();

            foreach (var key in staleKeys)
            {
                RemoveCore(key);
            }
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

    private void RemoveCore(YouTubeCacheKey key)
    {
        if (_entries.Remove(key, out var entry))
        {
            _totalBytes -= entry.Buffer.Length;
        }
    }

    private sealed class Entry(ChunkedBuffer buffer, string? formatId, string? container)
    {
        public ChunkedBuffer Buffer { get; } = buffer;

        public string? FormatId { get; } = formatId;

        public string? Container { get; } = container;
    }
}
