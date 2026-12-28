namespace MARS.Discord.Application.Models;

/// <summary>Итог ручного запуска проверки техканала.</summary>
public sealed record DiscordHealthProbeResult(
    bool Success,
    int? LatencyMs,
    string? Error,
    DiscordHealthProbeStatusSnapshot Status
);
