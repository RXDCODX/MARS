namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Heartbeat пользовательского скрипта с версией и набором доступных GM_* прав.
/// </summary>
public sealed record CookieUserscriptHeartbeatRequest(
    string? Provider,
    string? LoaderVersion = null,
    int? ScriptRevision = null,
    IReadOnlyList<string>? Capabilities = null
);
