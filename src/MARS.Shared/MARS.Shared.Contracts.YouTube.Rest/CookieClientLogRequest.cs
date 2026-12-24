namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Запись журнала, отправленная userscript из браузера.
/// </summary>
public sealed record CookieClientLogRequest(
    string? Provider,
    string? Level,
    string? Action,
    string? Message,
    string? LoaderVersion = null,
    int? ScriptRevision = null
);
