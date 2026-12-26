namespace MARS.Twitch.Infrastructure.Services.Connection;

/// <summary>Потокобезопасный снимок диагностики живости чата Twitch.</summary>
public sealed class TwitchChatLivenessSnapshot
{
    public DateTimeOffset? LastProbeAtUtc { get; set; }

    public bool? LastProbeSucceeded { get; set; }

    public string? LastProbeError { get; set; }

    public int? LastProbeLatencyMs { get; set; }

    public DateTimeOffset? LastPingAtUtc { get; set; }
}
