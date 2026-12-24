namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Последняя попытка синхронизации cookies из userscript.
/// </summary>
public sealed record CookieSyncHealthDto(
    DateTimeOffset OccurredAtUtc,
    string Outcome,
    string Message,
    int? CookieCount,
    IReadOnlyList<string> Domains,
    int? Revision,
    bool? MatchesStoredJar
);
