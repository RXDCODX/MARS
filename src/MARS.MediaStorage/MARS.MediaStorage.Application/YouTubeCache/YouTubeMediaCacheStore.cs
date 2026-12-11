using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Потокобезопасный LRU-кеш медиа YouTube в managed-куче.
/// </summary>
/// <remarks>
/// <para>
/// Бюджет общий на аудио и видео. Вытесняются только незакреплённые записи,
/// самые старые по <see cref="Entry.LastAccessUtc"/>; любое обращение (в том
/// числе <see cref="TryOpen"/>) продлевает пин на <c>PinWindowMinutes</c>.
/// Если места нет и все записи закреплены, запись отклоняется с понятной
/// причиной — вытеснять «текущий» трек нельзя.
/// </para>
/// <para>
/// Удаление из словаря не освобождает чанки, пока их держит открытый
/// <see cref="ChunkedBufferStream"/>: данные доживают до конца запроса.
/// </para>
/// </remarks>
public sealed class YouTubeMediaCacheStore
{
    private readonly Lock _sync = new();
    private readonly Dictionary<EntryKey, Entry> _entries = new();
    private readonly YouTubeCacheOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<YouTubeMediaCacheStore> _logger;
    private long _totalBytes;

    public YouTubeMediaCacheStore(
        IOptions<YouTubeCacheOptions> options,
        TimeProvider timeProvider,
        ILogger<YouTubeMediaCacheStore> logger
    )
    {
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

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
            var key = new EntryKey(videoId, kind);
            var length = buffer.Length;
            var budget = Math.Max(0, _options.BudgetBytes);

            if (length > budget)
            {
                throw new InvalidOperationException(
                    $"Файл {YouTubeCachePaths.KindName(kind)} ролика {videoId} занимает "
                        + $"{length} байт и не помещается в бюджет кеша {budget} байт."
                );
            }

            var existingLength = _entries.TryGetValue(key, out var previous)
                ? previous.Buffer.Length
                : 0;
            var available = budget - (_totalBytes - existingLength);
            var needed = length - available;

            if (needed > 0)
            {
                var now = _timeProvider.GetUtcNow();
                var candidates = _entries
                    .Where(pair => pair.Key != key && !IsPinned(pair.Value, now))
                    .OrderBy(pair => pair.Value.LastAccessUtc)
                    .ToList();

                var candidatesBytes = candidates.Sum(pair => pair.Value.Buffer.Length);
                if (candidatesBytes < needed)
                {
                    throw new InvalidOperationException(
                        $"Недостаточно места в кеше YouTube: нужно освободить {needed} байт, "
                            + $"доступно к вытеснению {candidatesBytes} байт. "
                            + "Остальные записи закреплены окном текущего трека."
                    );
                }

                foreach (var candidate in candidates)
                {
                    if (needed <= 0)
                    {
                        break;
                    }

                    _entries.Remove(candidate.Key);
                    _totalBytes -= candidate.Value.Buffer.Length;
                    needed -= candidate.Value.Buffer.Length;
                    _logger.LogInformation(
                        "YouTube cache evicted {VideoId} {Kind} ({Bytes} bytes) to free budget",
                        candidate.Key.VideoId,
                        YouTubeCachePaths.KindName(candidate.Key.Kind),
                        candidate.Value.Buffer.Length
                    );
                }
            }

            if (previous is not null)
            {
                _entries.Remove(key);
                _totalBytes -= existingLength;
            }

            var createdAt = _timeProvider.GetUtcNow();
            _entries[key] = new Entry(buffer, formatId, container, createdAt);
            _totalBytes += length;
        }
    }

    public YouTubeCacheReadResult? TryOpen(string videoId, YouTubeMediaKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        lock (_sync)
        {
            if (!_entries.TryGetValue(new EntryKey(videoId, kind), out var entry))
            {
                return null;
            }

            entry.LastAccessUtc = _timeProvider.GetUtcNow();

            return new YouTubeCacheReadResult(
                new ChunkedBufferStream(entry.Buffer),
                entry.Buffer.Length,
                entry.FormatId,
                entry.Container
            );
        }
    }

    /// <summary>
    /// Лежит ли файл вида в памяти прямо сейчас. Нужен, чтобы статус в БД
    /// <c>Ready</c> не пережил LRU-вытеснение и не отдавал мёртвую ссылку.
    /// </summary>
    public bool Contains(string videoId, YouTubeMediaKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        lock (_sync)
        {
            return _entries.ContainsKey(new EntryKey(videoId, kind));
        }
    }

    public void Remove(string videoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        lock (_sync)
        {
            RemoveCore(videoId, YouTubeMediaKind.Audio);
            RemoveCore(videoId, YouTubeMediaKind.Video);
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

    public YouTubeCacheStatistics GetStatistics()
    {
        lock (_sync)
        {
            return new YouTubeCacheStatistics(
                _entries.Count,
                _totalBytes,
                Math.Max(0, _options.BudgetBytes)
            );
        }
    }

    private void RemoveCore(string videoId, YouTubeMediaKind kind)
    {
        if (_entries.Remove(new EntryKey(videoId, kind), out var entry))
        {
            _totalBytes -= entry.Buffer.Length;
        }
    }

    private bool IsPinned(Entry entry, DateTimeOffset now) =>
        entry.LastAccessUtc + _options.PinWindow > now;

    private readonly record struct EntryKey(string VideoId, YouTubeMediaKind Kind);

    private sealed class Entry(
        ChunkedBuffer buffer,
        string? formatId,
        string? container,
        DateTimeOffset createdAt
    )
    {
        public ChunkedBuffer Buffer { get; } = buffer;

        public string? FormatId { get; } = formatId;

        public string? Container { get; } = container;

        public DateTimeOffset CreatedAtUtc { get; } = createdAt;

        public DateTimeOffset LastAccessUtc { get; set; } = createdAt;
    }
}
