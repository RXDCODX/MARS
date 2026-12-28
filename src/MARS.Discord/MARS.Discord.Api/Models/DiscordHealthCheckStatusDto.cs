using System.Globalization;
using MARS.Discord.Application.Models;

namespace MARS.Discord.Api.Models;

/// <summary>Состояние проверки техканала для API (ID канала — строкой).</summary>
public sealed record DiscordHealthCheckStatusDto(
    bool Configured,
    string? ChannelId,
    DiscordHealthProbeState State,
    DateTimeOffset? LastRunAtUtc,
    DateTimeOffset? LastSuccessAtUtc,
    int? LastLatencyMs,
    DateTimeOffset? NextRunAtUtc,
    int ConsecutiveFailures,
    string? LastError
)
{
    public static DiscordHealthCheckStatusDto From(DiscordHealthProbeStatusSnapshot snapshot) =>
        new(
            snapshot.Configured,
            snapshot.ChannelId?.ToString(CultureInfo.InvariantCulture),
            snapshot.State,
            snapshot.LastRunAtUtc,
            snapshot.LastSuccessAtUtc,
            snapshot.LastLatencyMs,
            snapshot.NextRunAtUtc,
            snapshot.ConsecutiveFailures,
            snapshot.LastError
        );

    public static DiscordHealthCheckStatusDto Disabled { get; } =
        new(false, null, DiscordHealthProbeState.Disabled, null, null, null, null, 0, null);
}
