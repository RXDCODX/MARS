namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Сохранённая запись журнала cookies.
/// </summary>
public sealed record StoredCookieEvent(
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
