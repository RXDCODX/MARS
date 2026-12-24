using MARS.Shared.Contracts.YouTube.Rest;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Потокобезопасный кэш успешных результатов поиска: ключ — нормализованный
/// запрос и лимит, TTL 5 минут, не больше 256 записей.
/// </summary>
public sealed class YouTubeSearchCache(TimeProvider timeProvider)
{
    private const int MaxEntries = 256;
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);
    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public IReadOnlyList<YouTubeSearchItemDto>? Get(string query, int limit)
    {
        var key = BuildKey(query, limit);

        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                return null;
            }

            if (entry.ExpiresAt > timeProvider.GetUtcNow())
            {
                return entry.Items;
            }

            _entries.Remove(key);

            return null;
        }
    }

    public void Set(string query, int limit, IReadOnlyList<YouTubeSearchItemDto> items)
    {
        var key = BuildKey(query, limit);
        var now = timeProvider.GetUtcNow();

        lock (_gate)
        {
            if (!_entries.ContainsKey(key) && _entries.Count >= MaxEntries)
            {
                Evict(now);
            }

            _entries[key] = new Entry(items.ToArray(), now.Add(Ttl));
        }
    }

    private void Evict(DateTimeOffset now)
    {
        var expired = _entries
            .Where(pair => pair.Value.ExpiresAt <= now)
            .Select(pair => pair.Key)
            .ToList();

        foreach (var key in expired)
        {
            _entries.Remove(key);
        }

        if (_entries.Count < MaxEntries)
        {
            return;
        }

        var oldestKey = _entries.MinBy(pair => pair.Value.ExpiresAt).Key;
        _entries.Remove(oldestKey);
    }

    private static string BuildKey(string query, int limit)
    {
        var normalized = string.Join(
            ' ',
            query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        );

        return $"{normalized.ToLowerInvariant()}\u001f{limit}";
    }

    private sealed record Entry(YouTubeSearchItemDto[] Items, DateTimeOffset ExpiresAt);
}
