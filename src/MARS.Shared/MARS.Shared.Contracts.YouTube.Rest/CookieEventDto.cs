namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Запись журнала cookies без секретов и значений cookies.
/// </summary>
public sealed record CookieEventDto(
    long Id,
    DateTimeOffset OccurredAtUtc,
    string? Provider,
    string Source,
    string Action,
    string Outcome,
    string Level,
    string Message,
    int? DurationMs,
    int? Revision
);
