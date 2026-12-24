namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Итог попытки синхронизации cookies из userscript.
/// </summary>
public sealed record CookieSyncAttempt(
    CookieProvider Provider,
    DateTimeOffset OccurredAtUtc,
    string Outcome,
    string Message,
    int? CookieCount,
    IReadOnlyList<string> Domains,
    int? Revision,
    int? ComparedJarRevision,
    bool? MatchesStoredJar
);
