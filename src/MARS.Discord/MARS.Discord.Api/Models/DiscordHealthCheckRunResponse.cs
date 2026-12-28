namespace MARS.Discord.Api.Models;

/// <summary>Результат ручной проверки техканала.</summary>
public sealed record DiscordHealthCheckRunResponse(
    bool Success,
    int? LatencyMs,
    string? Error,
    DiscordHealthCheckStatusDto Status
);
