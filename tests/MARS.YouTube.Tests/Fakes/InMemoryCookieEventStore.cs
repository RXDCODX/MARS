using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class InMemoryCookieEventStore : ICookieEventStore
{
    private readonly Lock _lock = new();
    private readonly List<StoredCookieEvent> _rows = [];
    private long _nextId = 1;

    public bool FailAdds { get; set; }

    public bool FailQueries { get; set; }

    public int? LastLimit { get; private set; }

    public string? LastProvider { get; private set; }

    public string? LastSource { get; private set; }

    public IReadOnlyList<StoredCookieEvent> Events
    {
        get
        {
            lock (_lock)
            {
                return _rows.ToList();
            }
        }
    }

    public Task AddAsync(CookieEventEntry entry, CancellationToken cancellationToken)
    {
        if (FailAdds)
        {
            return Task.FromException(new InvalidOperationException("event storage down"));
        }

        lock (_lock)
        {
            _rows.Add(
                new StoredCookieEvent(
                    _nextId++,
                    entry.OccurredAtUtc,
                    entry.Provider,
                    entry.Source,
                    entry.Action,
                    entry.Outcome,
                    entry.Level,
                    entry.Message,
                    entry.DurationMs,
                    entry.Revision
                )
            );
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StoredCookieEvent>> QueryAsync(
        string? provider,
        string? source,
        int limit,
        CancellationToken cancellationToken
    )
    {
        LastProvider = provider;
        LastSource = source;
        LastLimit = limit;

        if (FailQueries)
        {
            return Task.FromException<IReadOnlyList<StoredCookieEvent>>(
                new InvalidOperationException("event storage down")
            );
        }

        lock (_lock)
        {
            var rows = _rows
                .Where(item => provider is null || item.Provider == provider)
                .Where(item => source is null || item.Source == source)
                .OrderByDescending(item => item.OccurredAtUtc)
                .ThenByDescending(item => item.Id)
                .Take(limit)
                .ToList();

            return Task.FromResult<IReadOnlyList<StoredCookieEvent>>(rows);
        }
    }
}
