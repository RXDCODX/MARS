namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Результат последней живой проверки cookies.
/// </summary>
public sealed record CookieProbeHealthDto(
    DateTimeOffset? ProbedAtUtc,
    string? Source,
    string? Scope,
    string? Outcome,
    string? Stage,
    CookieProbeTargetRefDto? FailedTarget,
    string? Message
);
