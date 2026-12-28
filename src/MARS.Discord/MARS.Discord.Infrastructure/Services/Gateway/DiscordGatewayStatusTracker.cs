using MARS.Discord.Application.Models;

namespace MARS.Discord.Infrastructure.Services.Gateway;

/// <summary>
/// Потокобезопасная машина состояний gateway: хранит снимок для диагностики,
/// считает backoff переподключения и решает, не устал ли heartbeat. Не знает
/// про DSharpPlus и сеть, поэтому проверяется тестами без Discord.
/// </summary>
internal sealed class DiscordGatewayStatusTracker(
    TimeProvider timeProvider,
    DiscordGatewayReliabilityOptions options
)
{
    private readonly Lock _lock = new();
    private DiscordGatewayStatusSnapshot _snapshot = Empty();

    public DiscordGatewayReliabilityOptions Options => options;

    public DiscordGatewayStatusSnapshot Snapshot
    {
        get
        {
            lock (_lock)
            {
                return _snapshot;
            }
        }
    }

    public bool IsConnected => Snapshot.State == DiscordGatewayConnectionState.Connected;

    public void BeginInitialConnect()
    {
        lock (_lock)
        {
            _snapshot = _snapshot with
            {
                State = DiscordGatewayConnectionState.Connecting,
                IsConnected = false,
                ReconnectAttempts = _snapshot.ReconnectAttempts + 1,
                NextReconnectAtUtc = null,
            };
        }
    }

    public void MarkConnected(int? latencyMs)
    {
        var now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            _snapshot = _snapshot with
            {
                State = DiscordGatewayConnectionState.Connected,
                IsConnected = true,
                LastConnectedAtUtc = now,
                LastHeartbeatAtUtc = now,
                LastHeartbeatLatencyMs = latencyMs,
                LastError = null,
                NextReconnectAtUtc = null,
                ReconnectAttempts = 0,
            };
        }
    }

    public void RecordHeartbeat(int? latencyMs)
    {
        var now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            _snapshot = _snapshot with
            {
                LastHeartbeatAtUtc = now,
                LastHeartbeatLatencyMs = latencyMs ?? _snapshot.LastHeartbeatLatencyMs,
            };
        }
    }

    /// <summary>
    /// Фиксирует потерю соединения. Повторные события во время уже идущего
    /// восстановления не сбрасывают backoff и не плодят записи.
    /// </summary>
    public bool RecordConnectionLost(string reason, string? error, bool tokenInvalid)
    {
        var now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (_snapshot.State != DiscordGatewayConnectionState.Connected)
            {
                return false;
            }

            _snapshot = _snapshot with
            {
                State = tokenInvalid
                    ? DiscordGatewayConnectionState.Faulted
                    : DiscordGatewayConnectionState.Reconnecting,
                IsConnected = false,
                LastDisconnectedAtUtc = now,
                LastDisconnectReason = reason,
                LastError = error,
                ReconnectAttempts = 0,
                NextReconnectAtUtc = null,
            };
            return true;
        }
    }

    public void RecordTokenInvalid(string reason, string error)
    {
        var now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            _snapshot = _snapshot with
            {
                State = DiscordGatewayConnectionState.Faulted,
                IsConnected = false,
                LastDisconnectedAtUtc = now,
                LastDisconnectReason = reason,
                LastError = error,
                ReconnectAttempts = 0,
                NextReconnectAtUtc = null,
            };
        }
    }

    public void BeginReconnectAttempt()
    {
        lock (_lock)
        {
            var state =
                _snapshot.State == DiscordGatewayConnectionState.Faulted
                    ? DiscordGatewayConnectionState.Faulted
                    : DiscordGatewayConnectionState.Reconnecting;
            _snapshot = _snapshot with
            {
                State = state,
                IsConnected = false,
                ReconnectAttempts = _snapshot.ReconnectAttempts + 1,
                NextReconnectAtUtc = null,
            };
        }
    }

    public void RecordAttemptFailed(string? error, bool tokenInvalid)
    {
        var now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            var attempt = Math.Max(1, _snapshot.ReconnectAttempts);
            var state = tokenInvalid
                ? DiscordGatewayConnectionState.Faulted
                : DiscordGatewayConnectionState.Reconnecting;
            var reason = tokenInvalid ? "token-unauthorized" : _snapshot.LastDisconnectReason;
            _snapshot = _snapshot with
            {
                State = state,
                IsConnected = false,
                LastDisconnectReason = reason,
                LastError = error ?? _snapshot.LastError,
                NextReconnectAtUtc = now + options.GetReconnectDelay(attempt),
            };
        }
    }

    /// <summary>
    /// Сбрасывает ожидание backoff перед ручным переподключением, сохраняя
    /// текущее состояние до начала попытки.
    /// </summary>
    public void PrepareManualReconnect()
    {
        lock (_lock)
        {
            _snapshot = _snapshot with { IsConnected = false, NextReconnectAtUtc = null };
        }
    }

    public void RecordStopped()
    {
        lock (_lock)
        {
            _snapshot = _snapshot with
            {
                State = DiscordGatewayConnectionState.Disconnected,
                IsConnected = false,
                ReconnectAttempts = 0,
                NextReconnectAtUtc = null,
            };
        }
    }

    /// <summary>
    /// Сессия считается мёртвой, если с последнего подтверждённого heartbeat
    /// прошло больше допустимого числа интервалов.
    /// </summary>
    public bool IsHeartbeatTimedOut()
    {
        var now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (_snapshot.State != DiscordGatewayConnectionState.Connected)
            {
                return false;
            }

            if (_snapshot.LastHeartbeatAtUtc is not { } lastHeartbeat)
            {
                return true;
            }

            return now - lastHeartbeat >= options.HeartbeatTimeout;
        }
    }

    private static DiscordGatewayStatusSnapshot Empty() =>
        new(
            DiscordGatewayConnectionState.Disconnected,
            IsConnected: false,
            LastConnectedAtUtc: null,
            LastDisconnectedAtUtc: null,
            LastDisconnectReason: null,
            LastError: null,
            LastHeartbeatAtUtc: null,
            LastHeartbeatLatencyMs: null,
            ReconnectAttempts: 0,
            NextReconnectAtUtc: null
        );
}
