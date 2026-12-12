using System.Collections.Concurrent;
using MARS.Alerts.Models.Overlay.Ack;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace MARS.Alerts.Presentation.Overlay.Ack;

/// <summary>
/// In-memory реестр ожидаемых подтверждений оверлея.
/// </summary>
/// <remarks>
/// <para>
/// Подтверждение приходит в тот же процесс, который отправил событие, поэтому
/// хранение в памяти достаточно: переживать рестарт ожиданию не нужно.
/// Зависшие из-за рестарта строки закрывает владелец бизнес-правила по своему
/// дедлайну.
/// </para>
/// <para>
/// <see cref="IMessageBus"/> у Wolverine зарегистрирован как scoped, поэтому
/// публикация итога идёт через собственный scope, а не через захваченную
/// scoped-зависимость синглтона.
/// </para>
/// </remarks>
public sealed class AckTracker : IAckTracker
{
    private static readonly TimeSpan MinimumDelay = TimeSpan.FromMilliseconds(1);

    private readonly ConcurrentDictionary<Guid, PendingAck> _pending = new();
    private readonly ConcurrentDictionary<string, DateTime> _primaryConnections = new(
        StringComparer.Ordinal
    );

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBusinessActivityLogger _activity;
    private readonly TimeProvider _time;
    private readonly ILogger<AckTracker> _logger;

    public AckTracker(
        IServiceScopeFactory scopeFactory,
        IBusinessActivityLogger activity,
        TimeProvider time,
        ILogger<AckTracker> logger
    )
    {
        _scopeFactory = scopeFactory;
        _activity = activity;
        _time = time;
        _logger = logger;
    }

    public bool Register(
        Guid correlationId,
        string eventName,
        AckPolicy policy,
        IReadOnlyCollection<string> primaryConnections,
        Func<Task> redeliver
    )
    {
        if (primaryConnections.Count == 0)
        {
            _logger.LogWarning(
                "Событие {EventName} ({CorrelationId}) не отправлено: designated-оверлей не подключён",
                eventName,
                correlationId
            );

            _ = PublishOutcomeAsync(correlationId, eventName, false, "no-primary", 0);
            return false;
        }

        var pending = new PendingAck(eventName, policy, primaryConnections, redeliver);

        if (!_pending.TryAdd(correlationId, pending))
        {
            _logger.LogWarning(
                "Корреляция {CorrelationId} уже ожидает подтверждения; повторная регистрация пропущена",
                correlationId
            );

            return false;
        }

        Arm(correlationId, pending, policy.Pickup, AckStage.Pickup);
        return true;
    }

    public void Started(Guid correlationId, string connectionId)
    {
        if (!IsPrimaryConnection(connectionId))
        {
            _logger.LogDebug(
                "Сигнал started для {CorrelationId} от не-designated подключения {ConnectionId} проигнорирован",
                correlationId,
                connectionId
            );

            return;
        }

        if (!_pending.TryGetValue(correlationId, out var pending))
        {
            return;
        }

        lock (pending.Sync)
        {
            if (pending.Settled || pending.Stage != AckStage.Pickup)
            {
                return;
            }

            pending.Stage = AckStage.Playback;
            ArmLocked(correlationId, pending, pending.Policy.Playback, AckStage.Playback);
        }
    }

    public void Completed(Guid correlationId, string connectionId, bool success, string? error)
    {
        if (!IsPrimaryConnection(connectionId))
        {
            _logger.LogDebug(
                "Результат для {CorrelationId} от не-designated подключения {ConnectionId} проигнорирован",
                correlationId,
                connectionId
            );

            return;
        }

        if (!_pending.TryGetValue(correlationId, out var pending))
        {
            return;
        }

        if (success)
        {
            SettleSuccess(correlationId, pending);
        }
        else
        {
            FailAttempt(correlationId, pending, error ?? "playback-failed");
        }
    }

    public Task Fail(Guid correlationId, string eventName, string error)
    {
        if (_pending.TryRemove(correlationId, out var pending))
        {
            DisposeTimer(pending);
        }

        return PublishOutcomeAsync(correlationId, eventName, false, error, 0);
    }

    public void Abort(Guid correlationId, string reason)
    {
        if (!_pending.TryGetValue(correlationId, out var pending))
        {
            return;
        }

        FailAttempt(correlationId, pending, reason);
    }

    public void AbortConnection(string connectionId, string reason)
    {
        foreach (var (correlationId, pending) in _pending)
        {
            if (pending.PrimaryConnections.Contains(connectionId, StringComparer.Ordinal))
            {
                FailAttempt(correlationId, pending, reason);
            }
        }
    }

    public void RegisterPrimaryConnection(string connectionId)
    {
        _primaryConnections[connectionId] = _time.GetUtcNow().UtcDateTime;
    }

    public void UnregisterPrimaryConnection(string connectionId)
    {
        _primaryConnections.TryRemove(connectionId, out _);
    }

    public bool IsPrimaryConnection(string connectionId) =>
        _primaryConnections.ContainsKey(connectionId);

    public IReadOnlyCollection<string> SnapshotPrimaryConnections() =>
        _primaryConnections.Keys.ToArray();

    private void SettleSuccess(Guid correlationId, PendingAck pending)
    {
        if (!TrySettle(pending))
        {
            return;
        }

        _pending.TryRemove(correlationId, out _);
        DisposeTimer(pending);

        _ = PublishOutcomeAsync(correlationId, pending.EventName, true, null, pending.Attempt);
    }

    private void FailAttempt(Guid correlationId, PendingAck pending, string error)
    {
        bool retry;

        lock (pending.Sync)
        {
            if (pending.Settled)
            {
                return;
            }

            pending.LastError = error;

            if (pending.Attempt < pending.Policy.MaxAttempts)
            {
                pending.Attempt++;
                pending.Stage = AckStage.Pickup;
                retry = true;
            }
            else
            {
                pending.Settled = true;
                retry = false;
            }
        }

        if (retry)
        {
            _ = RedeliverAsync(correlationId, pending);
            return;
        }

        _pending.TryRemove(correlationId, out _);
        DisposeTimer(pending);

        _ = PublishOutcomeAsync(correlationId, pending.EventName, false, error, pending.Attempt);
    }

    private async Task RedeliverAsync(Guid correlationId, PendingAck pending)
    {
        if (_primaryConnections.IsEmpty)
        {
            SettleFailure(correlationId, pending, "no-primary", pending.Attempt);
            return;
        }

        Arm(correlationId, pending, pending.Policy.Pickup, AckStage.Pickup);

        try
        {
            await pending.Redeliver().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Повторная отправка события {EventName} ({CorrelationId}) не удалась",
                pending.EventName,
                correlationId
            );

            SettleFailure(correlationId, pending, "redeliver-failed", pending.Attempt);
        }
    }

    private void SettleFailure(Guid correlationId, PendingAck pending, string error, int attempts)
    {
        if (!TrySettle(pending))
        {
            return;
        }

        _pending.TryRemove(correlationId, out _);
        DisposeTimer(pending);

        _ = PublishOutcomeAsync(correlationId, pending.EventName, false, error, attempts);
    }

    private static bool TrySettle(PendingAck pending)
    {
        lock (pending.Sync)
        {
            if (pending.Settled)
            {
                return false;
            }

            pending.Settled = true;
            return true;
        }
    }

    private void OnDeadline(Guid correlationId, AckStage stage)
    {
        if (!_pending.TryGetValue(correlationId, out var pending))
        {
            return;
        }

        bool stale;

        lock (pending.Sync)
        {
            stale = pending.Settled || pending.Stage != stage;
        }

        if (stale)
        {
            return;
        }

        FailAttempt(
            correlationId,
            pending,
            stage == AckStage.Pickup ? "pickup-timeout" : "playback-timeout"
        );
    }

    private void Arm(Guid correlationId, PendingAck pending, TimeSpan delay, AckStage stage)
    {
        lock (pending.Sync)
        {
            ArmLocked(correlationId, pending, delay, stage);
        }
    }

    private void ArmLocked(Guid correlationId, PendingAck pending, TimeSpan delay, AckStage stage)
    {
        pending.Timer?.Dispose();

        var effectiveDelay = delay < MinimumDelay ? MinimumDelay : delay;

        pending.Timer = _time.CreateTimer(
            _ => OnDeadline(correlationId, stage),
            null,
            effectiveDelay,
            Timeout.InfiniteTimeSpan
        );
    }

    private static void DisposeTimer(PendingAck pending)
    {
        lock (pending.Sync)
        {
            pending.Timer?.Dispose();
            pending.Timer = null;
        }
    }

    private async Task PublishOutcomeAsync(
        Guid correlationId,
        string eventName,
        bool success,
        string? error,
        int attempts
    )
    {
        var outcome = new OverlayPlaybackReportedEvent
        {
            CorrelationId = correlationId,
            EventName = eventName,
            Success = success,
            Error = error,
            Attempts = attempts,
            ReportedAt = _time.GetUtcNow().UtcDateTime,
        };

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.PublishAsync(outcome).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Не удалось опубликовать итог проигрывания {EventName} ({CorrelationId})",
                eventName,
                correlationId
            );
        }

        _activity.Log(
            new BusinessActivity
            {
                Category = "overlay",
                Action = success ? "playback-confirmed" : "playback-failed",
                Summary = success
                    ? $"Событие {eventName} проиграно оверлеем"
                    : $"Событие {eventName} не проиграно: {error}",
                Outcome = success
                    ? BusinessActivityOutcome.Succeeded
                    : BusinessActivityOutcome.Rejected,
                SubjectType = "overlay-event",
                SubjectId = correlationId.ToString(),
                CorrelationId = correlationId.ToString(),
                Metadata = new Dictionary<string, string?>
                {
                    ["event"] = eventName,
                    ["attempts"] = attempts.ToString(),
                },
            }
        );
    }

    private enum AckStage
    {
        Pickup,
        Playback,
    }

    private sealed class PendingAck(
        string eventName,
        AckPolicy policy,
        IReadOnlyCollection<string> primaryConnections,
        Func<Task> redeliver
    )
    {
        public object Sync { get; } = new();

        public string EventName { get; } = eventName;

        public AckPolicy Policy { get; } = policy;

        public IReadOnlyCollection<string> PrimaryConnections { get; } = primaryConnections;

        public Func<Task> Redeliver { get; } = redeliver;

        public int Attempt { get; set; } = 1;

        public AckStage Stage { get; set; } = AckStage.Pickup;

        public string? LastError { get; set; }

        public ITimer? Timer { get; set; }

        public bool Settled { get; set; }
    }
}
