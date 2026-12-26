namespace MARS.Twitch.Infrastructure.Services.Connection;

/// <summary>Потокобезопасное хранилище диагностики живости чата Twitch.</summary>
public sealed class TwitchChatLivenessState : ITwitchChatLivenessState
{
    private readonly Lock _lock = new();
    private TwitchChatLivenessSnapshot _snapshot = new();

    public TwitchChatLivenessSnapshot Snapshot
    {
        get
        {
            lock (_lock)
            {
                return Copy(_snapshot);
            }
        }
    }

    public void RecordPing(DateTimeOffset atUtc)
    {
        lock (_lock)
        {
            var next = Copy(_snapshot);
            next.LastPingAtUtc = atUtc;
            _snapshot = next;
        }
    }

    public void RecordProbe(DateTimeOffset atUtc, bool succeeded, string? error, int? latencyMs)
    {
        lock (_lock)
        {
            var next = Copy(_snapshot);
            next.LastProbeAtUtc = atUtc;
            next.LastProbeSucceeded = succeeded;
            next.LastProbeError = succeeded ? null : error;
            next.LastProbeLatencyMs = succeeded ? latencyMs : null;
            _snapshot = next;
        }
    }

    private static TwitchChatLivenessSnapshot Copy(TwitchChatLivenessSnapshot source) =>
        new()
        {
            LastProbeAtUtc = source.LastProbeAtUtc,
            LastProbeSucceeded = source.LastProbeSucceeded,
            LastProbeError = source.LastProbeError,
            LastProbeLatencyMs = source.LastProbeLatencyMs,
            LastPingAtUtc = source.LastPingAtUtc,
        };
}
