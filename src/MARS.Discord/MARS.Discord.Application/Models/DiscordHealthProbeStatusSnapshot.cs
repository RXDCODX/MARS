namespace MARS.Discord.Application.Models;

/// <summary>Потокобезопасный снимок состояния проверки техканала Discord.</summary>
public sealed record DiscordHealthProbeStatusSnapshot(
    bool Configured,
    ulong? ChannelId,
    DiscordHealthProbeState State,
    DateTimeOffset? LastRunAtUtc,
    DateTimeOffset? LastSuccessAtUtc,
    int? LastLatencyMs,
    DateTimeOffset? NextRunAtUtc,
    int ConsecutiveFailures,
    string? LastError
);
