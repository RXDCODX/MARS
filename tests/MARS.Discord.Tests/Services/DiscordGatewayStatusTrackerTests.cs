using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.Gateway;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Логика супервизора gateway без сети: состояния, watchdog heartbeat, backoff
/// переподключения и диагностический снимок.
/// </summary>
public class DiscordGatewayStatusTrackerTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly DiscordGatewayReliabilityOptions _options = new()
    {
        HeartbeatInterval = TimeSpan.FromSeconds(10),
        MissedHeartbeatsBeforeReconnect = 2,
        InitialReconnectDelay = TimeSpan.FromSeconds(1),
        MaxReconnectDelay = TimeSpan.FromSeconds(60),
    };

    [Fact]
    public void InitialSnapshotIsDisconnectedAndEmpty()
    {
        var tracker = CreateTracker();

        var snapshot = tracker.Snapshot;

        Assert.Equal(DiscordGatewayConnectionState.Disconnected, snapshot.State);
        Assert.False(snapshot.IsConnected);
        Assert.Null(snapshot.LastConnectedAtUtc);
        Assert.Null(snapshot.LastDisconnectedAtUtc);
        Assert.Null(snapshot.LastDisconnectReason);
        Assert.Null(snapshot.LastError);
        Assert.Null(snapshot.LastHeartbeatAtUtc);
        Assert.Null(snapshot.LastHeartbeatLatencyMs);
        Assert.Equal(0, snapshot.ReconnectAttempts);
        Assert.Null(snapshot.NextReconnectAtUtc);
    }

    [Fact]
    public void ConnectFlowKeepsDiagnostics()
    {
        var tracker = CreateTracker();

        tracker.BeginInitialConnect();
        Assert.Equal(DiscordGatewayConnectionState.Connecting, tracker.Snapshot.State);

        tracker.MarkConnected(42);

        var snapshot = tracker.Snapshot;
        Assert.Equal(DiscordGatewayConnectionState.Connected, snapshot.State);
        Assert.True(snapshot.IsConnected);
        Assert.Equal(_time.UtcNow, snapshot.LastConnectedAtUtc);
        Assert.Equal(_time.UtcNow, snapshot.LastHeartbeatAtUtc);
        Assert.Equal(42, snapshot.LastHeartbeatLatencyMs);
        Assert.Equal(0, snapshot.ReconnectAttempts);
        Assert.Null(snapshot.NextReconnectAtUtc);
        Assert.Null(snapshot.LastError);
    }

    [Fact]
    public void HeartbeatUpdatesTimestampAndLatency()
    {
        var tracker = CreateTracker();
        tracker.MarkConnected(null);
        _time.UtcNow = _time.UtcNow.AddSeconds(15);

        tracker.RecordHeartbeat(37);

        Assert.Equal(_time.UtcNow, tracker.Snapshot.LastHeartbeatAtUtc);
        Assert.Equal(37, tracker.Snapshot.LastHeartbeatLatencyMs);

        _time.UtcNow = _time.UtcNow.AddSeconds(15);
        tracker.RecordHeartbeat(null);
        Assert.Equal(37, tracker.Snapshot.LastHeartbeatLatencyMs);
    }

    [Fact]
    public void HeartbeatWatchdogTriggersOnlyAfterAllowedMisses()
    {
        var tracker = CreateTracker();
        tracker.MarkConnected(10);

        _time.UtcNow = _time.UtcNow.AddSeconds(19);
        Assert.False(tracker.IsHeartbeatTimedOut());

        tracker.RecordHeartbeat(10);
        _time.UtcNow = _time.UtcNow.AddSeconds(19);
        Assert.False(tracker.IsHeartbeatTimedOut());

        _time.UtcNow = _time.UtcNow.AddSeconds(1);
        Assert.True(tracker.IsHeartbeatTimedOut());
    }

    [Fact]
    public void HeartbeatWatchdogIgnoresNotConnectedStates()
    {
        var tracker = CreateTracker();
        _time.UtcNow = _time.UtcNow.AddHours(1);

        Assert.False(tracker.IsHeartbeatTimedOut());

        tracker.MarkConnected(10);
        tracker.RecordConnectionLost("session-not-connected", "closed", tokenInvalid: false);
        _time.UtcNow = _time.UtcNow.AddHours(1);
        Assert.False(tracker.IsHeartbeatTimedOut());
    }

    [Fact]
    public void ConnectionLossIsRecordedOnceAndClearsConnected()
    {
        var tracker = CreateTracker();
        tracker.MarkConnected(20);
        _time.UtcNow = _time.UtcNow.AddSeconds(5);

        var first = tracker.RecordConnectionLost(
            "session-not-connected",
            "код 1006",
            tokenInvalid: false
        );
        _time.UtcNow = _time.UtcNow.AddSeconds(5);
        var duplicate = tracker.RecordConnectionLost(
            "heartbeat-timeout",
            "failures=5",
            tokenInvalid: false
        );

        Assert.True(first);
        Assert.False(duplicate);
        var snapshot = tracker.Snapshot;
        Assert.Equal(DiscordGatewayConnectionState.Reconnecting, snapshot.State);
        Assert.False(snapshot.IsConnected);
        Assert.Equal("session-not-connected", snapshot.LastDisconnectReason);
        Assert.Equal("код 1006", snapshot.LastError);
        Assert.Equal(_time.UtcNow, snapshot.LastDisconnectedAtUtc!.Value.AddSeconds(5));
        Assert.Equal(0, snapshot.ReconnectAttempts);
        Assert.Null(snapshot.NextReconnectAtUtc);
    }

    [Fact]
    public void TokenInvalidMovesToFaultedAndKeepsReason()
    {
        var tracker = CreateTracker();
        tracker.MarkConnected(20);

        Assert.True(
            tracker.RecordConnectionLost(
                "token-unauthorized",
                "401 Unauthorized",
                tokenInvalid: true
            )
        );

        var snapshot = tracker.Snapshot;
        Assert.Equal(DiscordGatewayConnectionState.Faulted, snapshot.State);
        Assert.Equal("token-unauthorized", snapshot.LastDisconnectReason);
        Assert.Equal("401 Unauthorized", snapshot.LastError);
        Assert.False(snapshot.IsConnected);
    }

    [Fact]
    public void MissingTokenCanBeRecordedBeforeConnect()
    {
        var tracker = CreateTracker();

        tracker.RecordTokenInvalid("token-missing", "Токен Discord не задан");

        Assert.Equal(DiscordGatewayConnectionState.Faulted, tracker.Snapshot.State);
        Assert.Equal("token-missing", tracker.Snapshot.LastDisconnectReason);
        Assert.Equal("Токен Discord не задан", tracker.Snapshot.LastError);
    }

    [Fact]
    public void ReconnectBackoffGrowsExponentiallyAndCapsAtSixtySeconds()
    {
        var tracker = CreateTracker();
        tracker.MarkConnected(10);
        tracker.RecordConnectionLost("heartbeat-timeout", null, tokenInvalid: false);

        var expectedSeconds = new[] { 1, 2, 4, 8, 16, 32, 60, 60 };
        for (var index = 0; index < expectedSeconds.Length; index++)
        {
            tracker.BeginReconnectAttempt();
            Assert.Equal(index + 1, tracker.Snapshot.ReconnectAttempts);

            tracker.RecordAttemptFailed("network down", tokenInvalid: false);

            Assert.Equal(
                TimeSpan.FromSeconds(expectedSeconds[index]),
                tracker.Snapshot.NextReconnectAtUtc!.Value - _time.UtcNow
            );
            Assert.Equal(DiscordGatewayConnectionState.Reconnecting, tracker.Snapshot.State);
        }
    }

    [Fact]
    public void InitialConnectFailureStartsBackoffAtOneSecondThenDoubles()
    {
        var tracker = CreateTracker();

        tracker.BeginInitialConnect();
        Assert.Equal(1, tracker.Snapshot.ReconnectAttempts);

        var expectedSeconds = new[] { 1, 2, 4, 8, 16, 32, 60, 60 };
        for (var index = 0; index < expectedSeconds.Length; index++)
        {
            tracker.RecordAttemptFailed("network down", tokenInvalid: false);
            Assert.Equal(
                TimeSpan.FromSeconds(expectedSeconds[index]),
                tracker.Snapshot.NextReconnectAtUtc!.Value - _time.UtcNow
            );

            tracker.BeginReconnectAttempt();
        }
    }

    [Fact]
    public void FailedAttemptWithInvalidTokenStaysFaulted()
    {
        var tracker = CreateTracker();
        tracker.RecordTokenInvalid("token-missing", "Токен Discord не задан");

        tracker.BeginReconnectAttempt();
        tracker.RecordAttemptFailed("Unauthorized: Unauthorized", tokenInvalid: true);

        var snapshot = tracker.Snapshot;
        Assert.Equal(DiscordGatewayConnectionState.Faulted, snapshot.State);
        Assert.Equal("token-unauthorized", snapshot.LastDisconnectReason);
        Assert.Equal("Unauthorized: Unauthorized", snapshot.LastError);
        Assert.NotNull(snapshot.NextReconnectAtUtc);
    }

    [Fact]
    public void SuccessfulReconnectResetsAttemptsButKeepsLastDisconnectHistory()
    {
        var tracker = CreateTracker();
        tracker.MarkConnected(10);
        tracker.RecordConnectionLost("session-not-connected", "closed", tokenInvalid: false);
        tracker.BeginReconnectAttempt();
        tracker.RecordAttemptFailed("network down", tokenInvalid: false);

        _time.UtcNow = _time.UtcNow.AddSeconds(30);
        tracker.MarkConnected(25);

        var snapshot = tracker.Snapshot;
        Assert.Equal(DiscordGatewayConnectionState.Connected, snapshot.State);
        Assert.True(snapshot.IsConnected);
        Assert.Equal(0, snapshot.ReconnectAttempts);
        Assert.Null(snapshot.NextReconnectAtUtc);
        Assert.Null(snapshot.LastError);
        Assert.Equal("session-not-connected", snapshot.LastDisconnectReason);
        Assert.Equal(_time.UtcNow, snapshot.LastConnectedAtUtc);
        Assert.Equal(25, snapshot.LastHeartbeatLatencyMs);
    }

    [Fact]
    public void StoppedTrackerIsDisconnectedAndDoesNotKeepNextAttempt()
    {
        var tracker = CreateTracker();
        tracker.MarkConnected(10);
        tracker.RecordConnectionLost("session-not-connected", "closed", tokenInvalid: false);
        tracker.BeginReconnectAttempt();
        tracker.RecordAttemptFailed("network down", tokenInvalid: false);

        tracker.RecordStopped();

        var snapshot = tracker.Snapshot;
        Assert.Equal(DiscordGatewayConnectionState.Disconnected, snapshot.State);
        Assert.False(snapshot.IsConnected);
        Assert.Null(snapshot.NextReconnectAtUtc);
    }

    private DiscordGatewayStatusTracker CreateTracker() => new(_time, _options);
}
