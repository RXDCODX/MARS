namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Запись журнала событий cookies без чувствительных данных.
/// </summary>
public sealed record CookieEventEntry(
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
