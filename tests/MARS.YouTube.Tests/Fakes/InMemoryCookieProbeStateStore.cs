using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class InMemoryCookieProbeStateStore : ICookieProbeStateStore
{
    private readonly Lock _lock = new();
    private readonly List<CookieProbeState> _rows = [];

    public bool FailReads { get; set; }

    public bool FailWrites { get; set; }

    public IReadOnlyList<CookieProbeState> Rows
    {
        get
        {
            lock (_lock)
            {
                return _rows.ToList();
            }
        }
    }

    public void Seed(CookieProbeState state)
    {
        lock (_lock)
        {
            _rows.RemoveAll(item => item.Provider == state.Provider);
            _rows.Add(state);
        }
    }

    public Task<IReadOnlyList<CookieProbeState>> GetAllAsync(CancellationToken cancellationToken)
    {
        if (FailReads)
        {
            return Task.FromException<IReadOnlyList<CookieProbeState>>(
                new InvalidOperationException("probe state storage down")
            );
        }

        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<CookieProbeState>>(_rows.ToList());
        }
    }

    public Task RecordAsync(CookieProbeState state, CancellationToken cancellationToken)
    {
        if (FailWrites)
        {
            return Task.FromException(new InvalidOperationException("probe state storage down"));
        }

        lock (_lock)
        {
            var index = _rows.FindIndex(item => item.Provider == state.Provider);

            if (index >= 0 && _rows[index].ProbedAtUtc > state.ProbedAtUtc)
            {
                return Task.CompletedTask;
            }

            if (index < 0)
            {
                _rows.Add(state);
            }
            else
            {
                _rows[index] = state;
            }
        }

        return Task.CompletedTask;
    }
}
