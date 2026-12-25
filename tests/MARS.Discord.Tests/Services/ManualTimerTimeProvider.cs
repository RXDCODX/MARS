namespace MARS.Discord.Tests.Services;

/// <summary>
/// Ручные часы с управляемыми таймерами: позволяют проверить отложенную
/// очистку по TTL и повтор фонового сервиса без реального ожидания.
/// </summary>
internal sealed class ManualTimerTimeProvider : TimeProvider
{
    private readonly object _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _utcNow = new(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);

    public DateTimeOffset UtcNow
    {
        get => GetUtcNow();
        set => AdvanceTo(value);
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _utcNow;
        }
    }

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public int TimerCount
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count;
            }
        }
    }

    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period
    )
    {
        var timer = new ManualTimer(this, callback, state);
        lock (_gate)
        {
            _timers.Add(timer);
        }

        timer.Change(dueTime, period);

        return timer;
    }

    public void AdvanceTo(DateTimeOffset target)
    {
        while (true)
        {
            ManualTimer? next;
            DateTimeOffset nextDue;

            lock (_gate)
            {
                next = _timers
                    .Where(timer => timer.Enabled && timer.NextDueUtc <= target)
                    .OrderBy(timer => timer.NextDueUtc)
                    .FirstOrDefault();

                if (next is null)
                {
                    _utcNow = target > _utcNow ? target : _utcNow;
                    return;
                }

                nextDue = next.NextDueUtc;
                if (nextDue > _utcNow)
                {
                    _utcNow = nextDue;
                }

                next.AdvanceAfterFire();
            }

            next.Fire();
        }
    }

    private void Remove(ManualTimer timer)
    {
        lock (_gate)
        {
            _timers.Remove(timer);
        }
    }

    private sealed class ManualTimer(
        ManualTimerTimeProvider owner,
        TimerCallback callback,
        object? state
    ) : ITimer
    {
        private readonly object _gate = new();
        private bool _disposed;
        private TimeSpan _period = Timeout.InfiniteTimeSpan;

        public bool Enabled { get; private set; }

        public DateTimeOffset NextDueUtc { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return false;
                }

                if (dueTime == Timeout.InfiniteTimeSpan)
                {
                    Enabled = false;
                    return true;
                }

                Enabled = true;
                var now = owner.GetUtcNow();
                NextDueUtc = now + (dueTime > TimeSpan.Zero ? dueTime : TimeSpan.Zero);
                _period = period;
                return true;
            }
        }

        public void AdvanceAfterFire()
        {
            lock (_gate)
            {
                if (!Enabled)
                {
                    return;
                }

                if (_period == Timeout.InfiniteTimeSpan || _period <= TimeSpan.Zero)
                {
                    Enabled = false;
                    return;
                }

                NextDueUtc += _period;
            }
        }

        public void Fire()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }
            }

            callback(state);
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                Enabled = false;
            }

            owner.Remove(this);
            GC.SuppressFinalize(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
