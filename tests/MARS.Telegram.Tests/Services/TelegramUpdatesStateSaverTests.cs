using MARS.Telegram.Infrastructure.MTProto.BotService;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Фоновый цикл сохранения состояния: состояние читается вне колбэка
/// UpdateManager, снимок пишется только при пустой очереди, записи не идут
/// параллельно, а ошибка записи не останавливает цикл.
/// </summary>
public class TelegramUpdatesStateSaverTests
{
    [Fact]
    public async Task Первый_Запрос_Сохраняет_Сразу_И_Выгружает_Пиры()
    {
        var ct = TestContext.Current.CancellationToken;
        var clock = new ManualTimeProvider(Start());
        var saved = 0;
        var flushed = 0;
        using var saver = Create(
            clock,
            persist: (_, _) =>
            {
                Interlocked.Increment(ref saved);
                return Task.CompletedTask;
            },
            flush: _ =>
            {
                Interlocked.Increment(ref flushed);
                return Task.CompletedTask;
            }
        );
        saver.Start();

        saver.RequestSave();
        await WaitUntilAsync(
            () => Volatile.Read(ref saved) == 1 && Volatile.Read(ref flushed) == 1,
            ct
        );

        Assert.Equal(1, Volatile.Read(ref saved));
        Assert.Equal(1, Volatile.Read(ref flushed));
        await saver.StopAsync(ct);
    }

    [Fact]
    public async Task Debounced_Сохранение_Ждёт_Интервала()
    {
        var ct = TestContext.Current.CancellationToken;
        var clock = new ManualTimeProvider(Start());
        var saved = 0;
        var flushed = 0;
        using var saver = Create(
            clock,
            persist: (_, _) =>
            {
                Interlocked.Increment(ref saved);
                return Task.CompletedTask;
            },
            flush: _ =>
            {
                Interlocked.Increment(ref flushed);
                return Task.CompletedTask;
            }
        );
        saver.Start();

        saver.RequestSave();
        await WaitUntilAsync(
            () => Volatile.Read(ref saved) == 1 && Volatile.Read(ref flushed) == 1,
            ct
        );

        saver.RequestSave();
        clock.Advance(TimeSpan.FromSeconds(29));
        await Task.Delay(100, ct);
        Assert.Equal(1, Volatile.Read(ref saved));

        clock.Advance(TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => Volatile.Read(ref saved) == 2, ct);
        Assert.Equal(2, Volatile.Read(ref flushed));
        await saver.StopAsync(ct);
    }

    [Fact]
    public async Task Debounced_Сохранение_Не_Пишет_При_Непустой_Очереди()
    {
        var ct = TestContext.Current.CancellationToken;
        var clock = new ManualTimeProvider(Start());
        var pending = 1;
        var saved = 0;
        using var saver = Create(
            clock,
            pending: () => Volatile.Read(ref pending) != 0,
            persist: (_, _) =>
            {
                Interlocked.Increment(ref saved);
                return Task.CompletedTask;
            }
        );
        saver.Start();

        saver.RequestSave();
        clock.Advance(TimeSpan.FromSeconds(30));
        await Task.Delay(100, ct);
        Assert.Equal(0, Volatile.Read(ref saved));

        Volatile.Write(ref pending, 0);
        saver.RequestSave();
        await WaitUntilAsync(() => Volatile.Read(ref saved) == 1, ct);
        await saver.StopAsync(ct);
    }

    [Fact]
    public async Task ForceSave_Пропускает_Сохранение_При_Непустой_Очереди()
    {
        var ct = TestContext.Current.CancellationToken;
        var clock = new ManualTimeProvider(Start());
        var pending = 1;
        var saved = 0;
        using var saver = Create(
            clock,
            pending: () => Volatile.Read(ref pending) != 0,
            persist: (_, _) =>
            {
                Interlocked.Increment(ref saved);
                return Task.CompletedTask;
            }
        );
        saver.Start();

        Assert.False(await saver.ForceSaveAsync(ct));
        Assert.Equal(0, Volatile.Read(ref saved));

        Volatile.Write(ref pending, 0);
        Assert.True(await saver.ForceSaveAsync(ct));
        Assert.Equal(1, Volatile.Read(ref saved));
        await saver.StopAsync(ct);
    }

    [Fact]
    public async Task Записи_Состояния_Не_Идут_Параллельно()
    {
        var ct = TestContext.Current.CancellationToken;
        var clock = new ManualTimeProvider(Start());
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var active = 0;
        var maxActive = 0;
        var saved = 0;
        using var saver = Create(
            clock,
            persist: async (_, _) =>
            {
                var current = Interlocked.Increment(ref active);
                InterlockedMax(ref maxActive, current);
                Interlocked.Increment(ref saved);
                started.TrySetResult();
                await release.Task;
                Interlocked.Decrement(ref active);
            }
        );
        saver.Start();

        var first = saver.ForceSaveAsync(ct);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        var second = saver.ForceSaveAsync(ct);
        Assert.False(second.IsCompleted);
        Assert.Equal(1, Volatile.Read(ref maxActive));

        release.TrySetResult();
        Assert.True(await first.WaitAsync(TimeSpan.FromSeconds(5), ct));
        Assert.True(await second.WaitAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal(1, Volatile.Read(ref maxActive));
        Assert.Equal(2, Volatile.Read(ref saved));
        await saver.StopAsync(ct);
    }

    [Fact]
    public async Task Ошибка_Записи_Не_Останавливает_Цикл()
    {
        var ct = TestContext.Current.CancellationToken;
        var clock = new ManualTimeProvider(Start());
        var attempts = 0;
        var flushed = 0;
        using var saver = Create(
            clock,
            persist: (_, _) =>
            {
                if (Interlocked.Increment(ref attempts) == 1)
                {
                    throw new InvalidOperationException("база недоступна");
                }

                return Task.CompletedTask;
            },
            flush: _ =>
            {
                Interlocked.Increment(ref flushed);
                return Task.CompletedTask;
            }
        );
        saver.Start();

        Assert.False(await saver.ForceSaveAsync(ct));
        Assert.True(await saver.ForceSaveAsync(ct));
        Assert.Equal(2, Volatile.Read(ref attempts));
        Assert.Equal(2, Volatile.Read(ref flushed));
        await saver.StopAsync(ct);
    }

    [Fact]
    public async Task Без_Менеджера_Состояние_Не_Пишется_Но_Пиры_Выгружаются()
    {
        var ct = TestContext.Current.CancellationToken;
        var clock = new ManualTimeProvider(Start());
        var saved = 0;
        var flushed = 0;
        using var saver = Create(
            clock,
            serialize: () => null,
            persist: (_, _) =>
            {
                Interlocked.Increment(ref saved);
                return Task.CompletedTask;
            },
            flush: _ =>
            {
                Interlocked.Increment(ref flushed);
                return Task.CompletedTask;
            }
        );
        saver.Start();

        Assert.False(await saver.ForceSaveAsync(ct));
        Assert.Equal(0, Volatile.Read(ref saved));
        Assert.Equal(1, Volatile.Read(ref flushed));
        await saver.StopAsync(ct);
    }

    private static DateTimeOffset Start() => new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static TelegramUpdatesStateSaver Create(
        ManualTimeProvider clock,
        Func<bool>? pending = null,
        Func<string?>? serialize = null,
        Func<string, CancellationToken, Task>? persist = null,
        Func<CancellationToken, Task>? flush = null
    ) =>
        new(
            TimeSpan.FromSeconds(30),
            clock,
            pending ?? (() => false),
            serialize ?? (() => "{}"),
            persist ?? ((_, _) => Task.CompletedTask),
            flush ?? (_ => Task.CompletedTask),
            NullLogger.Instance
        );

    private static void InterlockedMax(ref int target, int value)
    {
        var current = Volatile.Read(ref target);
        while (current < value)
        {
            var observed = Interlocked.CompareExchange(ref target, value, current);
            if (observed == current)
            {
                return;
            }

            current = observed;
        }
    }

    private static async Task WaitUntilAsync(
        Func<bool> condition,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));

        while (!condition())
        {
            try
            {
                await Task.Delay(10, timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Условие не выполнено за 5 с");
            }
        }
    }

    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private readonly object _sync = new();
        private readonly List<ManualTimer> _timers = [];
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow()
        {
            lock (_sync)
            {
                return _now;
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
            lock (_sync)
            {
                _timers.Add(timer);
            }

            timer.Change(dueTime, period);
            return timer;
        }

        public void Advance(TimeSpan delta)
        {
            List<ManualTimer> due = [];
            lock (_sync)
            {
                _now += delta;
                foreach (var timer in _timers)
                {
                    if (timer.IsDue(_now))
                    {
                        due.Add(timer);
                    }
                }
            }

            foreach (var timer in due)
            {
                timer.Fire(_now);
            }
        }

        private sealed class ManualTimer(
            ManualTimeProvider owner,
            TimerCallback callback,
            object? state
        ) : ITimer
        {
            private DateTimeOffset? _dueAt;
            private bool _disposed;

            public bool IsDue(DateTimeOffset now) => !_disposed && _dueAt is { } due && due <= now;

            public void Fire(DateTimeOffset now)
            {
                TimerCallback? fire = null;
                object? fireState = null;
                lock (owner._sync)
                {
                    if (_disposed || _dueAt is not { } due || due > now)
                    {
                        return;
                    }

                    _dueAt = null;
                    fire = callback;
                    fireState = state;
                }

                fire(fireState);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (owner._sync)
                {
                    if (_disposed)
                    {
                        return false;
                    }

                    // Цикл сохранения использует только одноразовые таймеры.
                    _dueAt = dueTime == Timeout.InfiniteTimeSpan ? null : owner._now + dueTime;
                    return true;
                }
            }

            public void Dispose()
            {
                lock (owner._sync)
                {
                    _disposed = true;
                    _dueAt = null;
                    owner._timers.Remove(this);
                }
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
