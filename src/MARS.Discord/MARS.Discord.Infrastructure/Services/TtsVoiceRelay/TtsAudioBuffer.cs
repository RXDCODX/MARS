using System.Collections.Concurrent;
using MARS.Discord.Application.Ports;

namespace MARS.Discord.Infrastructure.Services.TtsVoiceRelay;

/// <summary>
/// Буфер готовых WAV-фраз TTS в памяти процесса.
/// </summary>
/// <remarks>
/// Lavalink забирает фразу по URL, поэтому она должна пережить момент между
/// ответом сервиса и запросом внешнего узла. Дольше нескольких минут запись не
/// нужна: если Lavalink не успел её скачать, повторный синтез дешевле, чем
/// неограниченный рост памяти. Записи вытесняются по возрасту, по количеству и
/// по суммарному размеру; просроченные удаляются лениво, при обращении к
/// буферу, чтобы не держать фоновый таймер в тестах и в хосте.
/// </remarks>
public class TtsAudioBuffer : ITtsAudioBuffer
{
    /// <summary>Сколько фраз хранится одновременно, прежде чем вытесняются старые.</summary>
    private const int MaxEntryCount = 64;

    /// <summary>
    /// Суммарный потолок памяти. Фраза TTS — это секунды речи, а не минуты,
    /// поэтому 128 МБ с запасом покрывают параллельные озвучки нескольких
    /// гильдий.
    /// </summary>
    private const long MaxTotalBytes = 128L * 1024 * 1024;

    /// <summary>Сколько живёт запись, если её так и не забрали.</summary>
    public static readonly TimeSpan EntryLifetime = TimeSpan.FromMinutes(5);

    private const int MaxIdLength = 128;
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly ILogger<TtsAudioBuffer> _logger;
    private readonly Func<DateTimeOffset> _clock;
    private readonly int _maxEntryCount;
    private readonly long _maxTotalBytes;
    private readonly Lock _sync = new();
    private long _totalBytes;
    private long _nextSequence;
    private long _lastCleanupAtTicks;

    public TtsAudioBuffer(ILogger<TtsAudioBuffer> logger)
        : this(logger, () => DateTimeOffset.UtcNow) { }

    /// <summary>
    /// Шов для тестов: часы и уменьшенные лимиты. В production используется
    /// публичный конструктор с системным временем и штатными лимитами.
    /// </summary>
    internal TtsAudioBuffer(
        ILogger<TtsAudioBuffer> logger,
        Func<DateTimeOffset> clock,
        int maxEntryCount = MaxEntryCount,
        long maxTotalBytes = MaxTotalBytes
    )
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _maxEntryCount = maxEntryCount;
        _maxTotalBytes = maxTotalBytes;
        _lastCleanupAtTicks = clock().UtcTicks;
    }

    public void Put(string id, byte[] wav)
    {
        if (!IsValidId(id))
        {
            // Релей формирует URL независимо от Put, поэтому отказ обязан быть
            // виден в журнале: иначе узел получит ссылку на отсутствующий файл.
            _logger.LogWarning(
                "TTS-буфер: запись отклонена — невалидный идентификатор длиной {IdLength}",
                id?.Length ?? 0
            );
            return;
        }

        if (wav is null || wav.LongLength == 0)
        {
            _logger.LogWarning("TTS-буфер: запись {Id} отклонена — пустой WAV", id);
            return;
        }

        if (wav.LongLength > _maxTotalBytes)
        {
            _logger.LogWarning(
                "TTS-буфер: запись {Id} отклонена — {Size} байт при лимите {Limit}",
                id,
                wav.LongLength,
                _maxTotalBytes
            );
            return;
        }

        var now = _clock();

        lock (_sync)
        {
            CleanupExpired(now);

            if (_entries.TryRemove(id, out var replaced))
            {
                _totalBytes -= replaced.Wav.LongLength;
            }

            _entries[id] = new Entry(id, wav, now + EntryLifetime, ++_nextSequence);
            _totalBytes += wav.LongLength;

            EvictOverflow();
        }
    }

    public byte[]? Get(string id)
    {
        byte[]? result = null;

        if (IsValidId(id))
        {
            var now = _clock();

            if (_entries.TryGetValue(id, out var entry))
            {
                if (entry.ExpiresAt > now)
                {
                    result = entry.Wav;
                }
                else
                {
                    Remove(entry);
                }
            }

            CleanupIfDue(now);
        }

        return result;
    }

    private void Remove(Entry entry)
    {
        lock (_sync)
        {
            if (_entries.TryRemove(new KeyValuePair<string, Entry>(entry.Id, entry)))
            {
                _totalBytes -= entry.Wav.LongLength;
            }
        }
    }

    /// <summary>
    /// Чистит просроченные записи на читающем пути не чаще раза в минуту:
    /// запись и так удаляется при обращении к ней, а полный обход на каждом
    /// <see cref="Get"/> был бы лишней работой. <see cref="Put"/> чистит
    /// буфер всегда, поэтому мусор не копится и между чтениями.
    /// </summary>
    private void CleanupIfDue(DateTimeOffset now)
    {
        if (now.UtcTicks - Volatile.Read(ref _lastCleanupAtTicks) < CleanupInterval.Ticks)
        {
            return;
        }

        lock (_sync)
        {
            if (now.UtcTicks - _lastCleanupAtTicks >= CleanupInterval.Ticks)
            {
                CleanupExpired(now);
            }
        }
    }

    /// <summary>Вызывается под <see cref="_sync"/>.</summary>
    private void CleanupExpired(DateTimeOffset now)
    {
        foreach (var pair in _entries)
        {
            if (pair.Value.ExpiresAt <= now && _entries.TryRemove(pair.Key, out var removed))
            {
                _totalBytes -= removed.Wav.LongLength;
            }
        }

        Volatile.Write(ref _lastCleanupAtTicks, now.UtcTicks);
    }

    /// <summary>Вызывается под <see cref="_sync"/>.</summary>
    private void EvictOverflow()
    {
        while (_entries.Count > _maxEntryCount || _totalBytes > _maxTotalBytes)
        {
            Entry? oldest = null;

            foreach (var entry in _entries.Values)
            {
                if (oldest is null || entry.Sequence < oldest.Sequence)
                {
                    oldest = entry;
                }
            }

            if (oldest is null || !_entries.TryRemove(oldest.Id, out var removed))
            {
                break;
            }

            _totalBytes -= removed.Wav.LongLength;
        }
    }

    /// <summary>
    /// Идентификатор приходит из ссылки, поэтому допускается только
    /// предсказуемый набор символов: без пути, параметров и пробелов.
    /// </summary>
    private static bool IsValidId(string? id)
    {
        var result = !string.IsNullOrEmpty(id) && id.Length <= MaxIdLength;

        if (result)
        {
            foreach (var symbol in id!)
            {
                if (!char.IsAsciiLetterOrDigit(symbol) && symbol != '-')
                {
                    result = false;
                    break;
                }
            }
        }

        return result;
    }

    private sealed record Entry(string Id, byte[] Wav, DateTimeOffset ExpiresAt, long Sequence);
}
