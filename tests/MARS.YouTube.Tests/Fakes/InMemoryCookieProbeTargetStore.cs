using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class InMemoryCookieProbeTargetStore : ICookieProbeTargetStore
{
    private const int MaxTargetsPerProvider = 100;

    private readonly Lock _lock = new();
    private readonly List<CookieProbeTarget> _rows = [];

    public bool FailAll { get; set; }

    public bool FailReads { get; set; }

    public bool FailWrites { get; set; }

    public bool FailCounts { get; set; }

    public IReadOnlyDictionary<CookieProvider, int>? CountsOverride { get; set; }

    public List<(
        CookieProvider Provider,
        string Target,
        DateTimeOffset FailedAtUtc
    )> Recorded { get; } = [];

    public List<(
        CookieProvider Provider,
        string Target,
        DateTimeOffset CheckedAtUtc
    )> MarkedChecked { get; } = [];

    public List<(
        CookieProvider Provider,
        string Target,
        DateTimeOffset CheckedAtUtc,
        CookieProbeOutcome Outcome,
        string? Message
    )> CheckResults { get; } = [];

    public List<(CookieProvider Provider, string Target)> Removed { get; } = [];

    public IReadOnlyList<CookieProbeTarget> Rows
    {
        get
        {
            lock (_lock)
            {
                return _rows.ToList();
            }
        }
    }

    public void Add(CookieProbeTarget target)
    {
        lock (_lock)
        {
            _rows.Add(target);
        }
    }

    public Task RecordFailureAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset failedAtUtc,
        CancellationToken cancellationToken
    )
    {
        Recorded.Add((provider, target, failedAtUtc));

        if (FailAll || FailWrites)
        {
            return Task.FromException(new InvalidOperationException("probe target storage down"));
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == provider && item.Target == target);

            if (index >= 0)
            {
                var existing = _rows[index];
                _rows[index] = existing with
                {
                    FailureCount = existing.FailureCount + 1,
                    LastFailedAtUtc = failedAtUtc,
                };
            }
            else
            {
                _rows.Add(
                    new CookieProbeTarget(provider, target, 1, failedAtUtc, failedAtUtc, null)
                );
            }

            var providerRows = _rows.Where(item => item.Provider == provider).ToList();

            if (providerRows.Count > MaxTargetsPerProvider)
            {
                var evicted = providerRows
                    .Where(item => item.Target != target)
                    .OrderBy(item => item.LastFailedAtUtc)
                    .Take(providerRows.Count - MaxTargetsPerProvider)
                    .ToList();
                _rows.RemoveAll(item => evicted.Contains(item));
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CookieProbeTarget>> GetForProbeAsync(
        CookieProvider provider,
        int limit,
        CancellationToken cancellationToken
    )
    {
        if (FailAll || FailReads)
        {
            return Task.FromException<IReadOnlyList<CookieProbeTarget>>(
                new InvalidOperationException("probe target storage down")
            );
        }

        lock (_lock)
        {
            var rows = _rows
                .Where(item => item.Provider == provider)
                .OrderBy(item => item.LastCheckedAtUtc is null ? 0 : 1)
                .ThenBy(item => item.LastCheckedAtUtc)
                .ThenBy(item => item.FirstFailedAtUtc)
                .ThenBy(item => item.Target, StringComparer.Ordinal)
                .Take(Math.Max(0, limit))
                .ToList();

            return Task.FromResult<IReadOnlyList<CookieProbeTarget>>(rows);
        }
    }

    public Task MarkCheckedAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset checkedAtUtc,
        CancellationToken cancellationToken
    )
    {
        MarkedChecked.Add((provider, target, checkedAtUtc));

        if (FailAll || FailWrites)
        {
            return Task.FromException(new InvalidOperationException("probe target storage down"));
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == provider && item.Target == target);

            if (index >= 0)
            {
                _rows[index] = _rows[index] with { LastCheckedAtUtc = checkedAtUtc };
            }
        }

        return Task.CompletedTask;
    }

    public Task RecordCheckResultAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset checkedAtUtc,
        CookieProbeOutcome outcome,
        string? message,
        CancellationToken cancellationToken
    )
    {
        MarkedChecked.Add((provider, target, checkedAtUtc));
        CheckResults.Add((provider, target, checkedAtUtc, outcome, message));

        if (FailAll || FailWrites)
        {
            return Task.FromException(new InvalidOperationException("probe target storage down"));
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == provider && item.Target == target);

            if (index >= 0)
            {
                _rows[index] = _rows[index] with
                {
                    LastCheckedAtUtc = checkedAtUtc,
                    LastCheckedOutcome = outcome,
                    LastCheckedMessage = message,
                };
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CookieProbeTarget>> GetAllAsync(
        CookieProvider provider,
        CancellationToken cancellationToken
    )
    {
        if (FailAll || FailReads)
        {
            return Task.FromException<IReadOnlyList<CookieProbeTarget>>(
                new InvalidOperationException("probe target storage down")
            );
        }

        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<CookieProbeTarget>>(
                _rows.Where(item => item.Provider == provider).ToList()
            );
        }
    }

    public Task RemoveAsync(
        CookieProvider provider,
        string target,
        CancellationToken cancellationToken
    )
    {
        Removed.Add((provider, target));

        if (FailAll || FailWrites)
        {
            return Task.FromException(new InvalidOperationException("probe target storage down"));
        }

        lock (_lock)
        {
            _rows.RemoveAll(item => item.Provider == provider && item.Target == target);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<CookieProvider, int>> GetCountsAsync(
        CancellationToken cancellationToken
    )
    {
        if (FailAll || FailCounts)
        {
            return Task.FromException<IReadOnlyDictionary<CookieProvider, int>>(
                new InvalidOperationException("probe target storage down")
            );
        }

        if (CountsOverride is not null)
        {
            return Task.FromResult(CountsOverride);
        }

        lock (_lock)
        {
            var counts = Enum.GetValues<CookieProvider>()
                .ToDictionary(
                    provider => provider,
                    provider => _rows.Count(item => item.Provider == provider)
                );

            return Task.FromResult<IReadOnlyDictionary<CookieProvider, int>>(counts);
        }
    }
}
