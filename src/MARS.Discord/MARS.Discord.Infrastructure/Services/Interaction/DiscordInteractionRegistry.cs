using System.Collections.Concurrent;
using MARS.Discord.Application.Ports;
using static MARS.Shared.Constants.Discord.DiscordInteractionConstants;

namespace MARS.Discord.Infrastructure.Services.Interaction;

/// <summary>
/// Хранит отложенные interaction Discord в памяти процесса по случайному
/// correlation id. Записи удаляются по таймеру на момент истечения TTL, даже
/// если после регистрации обращений больше не было, чтобы токены не жили
/// дольше, чем их принимает Discord.
/// </summary>
public sealed class DiscordInteractionRegistry(TimeProvider timeProvider)
    : IDiscordInteractionRegistry,
        IDisposable
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly object _timerLock = new();
    private ITimer? _cleanupTimer;
    private DateTimeOffset? _scheduledExpiryUtc;

    public string Register(IDiscordInteractionSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        CleanupExpired();

        var correlationId = Guid.NewGuid().ToString("N");
        _entries[correlationId] = new Entry(session, timeProvider.GetUtcNow());
        ScheduleCleanup();

        return correlationId;
    }

    public bool TryGet(string correlationId, out IDiscordInteractionSession? session)
    {
        session = null;

        if (string.IsNullOrWhiteSpace(correlationId))
        {
            return false;
        }

        if (_entries.TryGetValue(correlationId, out var entry))
        {
            if (timeProvider.GetUtcNow() - entry.CreatedAtUtc >= CorrelationLifetime)
            {
                _entries.TryRemove(correlationId, out _);
                ScheduleCleanup();

                return false;
            }

            session = entry.Session;

            return true;
        }

        return false;
    }

    public bool Remove(string correlationId)
    {
        var removed =
            !string.IsNullOrWhiteSpace(correlationId) && _entries.TryRemove(correlationId, out _);

        if (removed)
        {
            ScheduleCleanup();
        }

        return removed;
    }

    public void Dispose()
    {
        lock (_timerLock)
        {
            _cleanupTimer?.Dispose();
            _cleanupTimer = null;
            _scheduledExpiryUtc = null;
        }

        _entries.Clear();
    }

    private void CleanupExpired()
    {
        var now = timeProvider.GetUtcNow();

        foreach (var pair in _entries)
        {
            if (now - pair.Value.CreatedAtUtc >= CorrelationLifetime)
            {
                _entries.TryRemove(pair.Key, out _);
            }
        }
    }

    private void OnTimer()
    {
        CleanupExpired();
        lock (_timerLock)
        {
            _scheduledExpiryUtc = null;
        }

        ScheduleCleanup();
    }

    private void ScheduleCleanup()
    {
        lock (_timerLock)
        {
            DateTimeOffset? earliestExpiry = null;

            foreach (var entry in _entries.Values)
            {
                var expiry = entry.CreatedAtUtc + CorrelationLifetime;
                if (earliestExpiry is null || expiry < earliestExpiry)
                {
                    earliestExpiry = expiry;
                }
            }

            if (earliestExpiry is null)
            {
                _cleanupTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                _scheduledExpiryUtc = null;
                return;
            }

            if (_cleanupTimer is null)
            {
                _cleanupTimer = timeProvider.CreateTimer(
                    static state => ((DiscordInteractionRegistry)state!).OnTimer(),
                    this,
                    DueTime(earliestExpiry.Value),
                    Timeout.InfiniteTimeSpan
                );
                _scheduledExpiryUtc = earliestExpiry;
                return;
            }

            if (_scheduledExpiryUtc != earliestExpiry)
            {
                _cleanupTimer.Change(DueTime(earliestExpiry.Value), Timeout.InfiniteTimeSpan);
                _scheduledExpiryUtc = earliestExpiry;
            }
        }
    }

    private TimeSpan DueTime(DateTimeOffset expiry)
    {
        var due = expiry - timeProvider.GetUtcNow();
        return due > TimeSpan.Zero ? due : TimeSpan.Zero;
    }

    private sealed record Entry(IDiscordInteractionSession Session, DateTimeOffset CreatedAtUtc);
}
