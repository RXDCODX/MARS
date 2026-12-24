namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Последняя клиентская запись журнала, отправленная userscript.
/// </summary>
public sealed record CookieClientLogHealthDto(
    DateTimeOffset OccurredAtUtc,
    string Level,
    string Action,
    string Message
);
