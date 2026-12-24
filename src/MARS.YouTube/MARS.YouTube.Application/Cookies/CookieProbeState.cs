namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Результат последней реальной живой проверки cookies провайдера.
/// </summary>
public sealed record CookieProbeState(
    CookieProvider Provider,
    DateTimeOffset ProbedAtUtc,
    string Source,
    string Scope,
    string Outcome,
    CookieProbeStage? Stage,
    string? FailedTarget,
    string? Message
);
