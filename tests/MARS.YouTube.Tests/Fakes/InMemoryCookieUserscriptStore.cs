using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class InMemoryCookieUserscriptStore : ICookieUserscriptStore
{
    private readonly Lock _lock = new();
    private readonly List<UserscriptRevision> _rows = [];
    private int _nextRevision = 1;

    public bool FailAll { get; set; }

    public IReadOnlyList<UserscriptRevision> Rows
    {
        get
        {
            lock (_lock)
            {
                return _rows.OrderByDescending(item => item.Revision).ToList();
            }
        }
    }

    public Task<UserscriptRevision?> GetActiveAsync(CancellationToken cancellationToken)
    {
        ThrowIfFailing();

        lock (_lock)
        {
            return Task.FromResult(_rows.OrderByDescending(item => item.Revision).FirstOrDefault());
        }
    }

    public Task<UserscriptRevision?> FindAsync(int revision, CancellationToken cancellationToken)
    {
        ThrowIfFailing();

        lock (_lock)
        {
            return Task.FromResult(_rows.FirstOrDefault(item => item.Revision == revision));
        }
    }

    public Task<IReadOnlyList<UserscriptRevision>> ListVisibleAsync(
        int keepUnpinned,
        CancellationToken cancellationToken
    )
    {
        ThrowIfFailing();

        lock (_lock)
        {
            var result = _rows
                .Where(item => item.IsPinned)
                .Concat(
                    _rows
                        .Where(item => !item.IsPinned)
                        .OrderByDescending(item => item.Revision)
                        .Take(Math.Max(0, keepUnpinned))
                )
                .DistinctBy(item => item.Revision)
                .OrderByDescending(item => item.Revision)
                .ToList();

            return Task.FromResult<IReadOnlyList<UserscriptRevision>>(result);
        }
    }

    public Task<UserscriptRevisionCreateResult> CreateAsync(
        string content,
        int sizeBytes,
        DateTimeOffset createdAtUtc,
        bool isPinned,
        int keepUnpinned,
        CancellationToken cancellationToken
    )
    {
        ThrowIfFailing();

        lock (_lock)
        {
            var created = new UserscriptRevision(
                _nextRevision++,
                content,
                isPinned,
                createdAtUtc,
                sizeBytes
            );
            _rows.Add(created);
            var pruned = _rows
                .Where(item => !item.IsPinned)
                .OrderByDescending(item => item.Revision)
                .Skip(Math.Max(0, keepUnpinned))
                .ToList();
            _rows.RemoveAll(pruned.Contains);

            return Task.FromResult(new UserscriptRevisionCreateResult(created, pruned));
        }
    }

    public Task<UserscriptRevision?> SetPinnedAsync(
        int revision,
        bool isPinned,
        CancellationToken cancellationToken
    )
    {
        ThrowIfFailing();

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Revision == revision);

            if (index < 0)
            {
                return Task.FromResult<UserscriptRevision?>(null);
            }

            var updated = _rows[index] with { IsPinned = isPinned };
            _rows[index] = updated;

            return Task.FromResult<UserscriptRevision?>(updated);
        }
    }

    private void ThrowIfFailing()
    {
        if (FailAll)
        {
            throw new InvalidOperationException("userscript storage down");
        }
    }
}
