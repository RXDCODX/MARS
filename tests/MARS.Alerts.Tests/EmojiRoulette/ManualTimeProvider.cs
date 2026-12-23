namespace MARS.Alerts.Tests.EmojiRoulette;

/// <summary>
/// Управляемое время: тест сам двигает часы и «срабатывает» таймеры, поэтому
/// ожидание кулдауна и интервала хода проверяется без реальных задержек.
/// </summary>
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private readonly Lock _lock = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return _now;
        }
    }

    /// <summary>Двигает часы и запускает все таймеры, чей срок наступил.</summary>
    public void Advance(TimeSpan delta)
    {
        List<ManualTimer> due;

        lock (_lock)
        {
            _now += delta;
            due = _timers.Where(timer => timer.IsDue(_now)).ToList();
            foreach (var timer in due)
            {
                _timers.Remove(timer);
            }
        }

        foreach (var timer in due)
        {
            timer.Fire();
        }
    }

    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period
    )
    {
        ManualTimer timer;

        lock (_lock)
        {
            timer = new ManualTimer(this, callback, state, _now + dueTime);
            _timers.Add(timer);
        }

        return timer;
    }

    private void Remove(ManualTimer timer)
    {
        lock (_lock)
        {
            _timers.Remove(timer);
        }
    }

    /// <summary>Таймер, который срабатывает только после сдвига часов тестом.</summary>
    private sealed class ManualTimer(
        ManualTimeProvider owner,
        TimerCallback callback,
        object? state,
        DateTimeOffset dueAt
    ) : ITimer
    {
        private DateTimeOffset _dueAt = dueAt;
        private bool _disposed;

        public bool IsDue(DateTimeOffset now) => !_disposed && now >= _dueAt;

        public void Fire()
        {
            if (!_disposed)
            {
                callback(state);
            }
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (owner._lock)
            {
                _dueAt = owner._now + dueTime;
            }

            return true;
        }

        public void Dispose()
        {
            _disposed = true;
            owner.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
