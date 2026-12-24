namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Наблюдаемое состояние userscript в браузере.
/// </summary>
public sealed record CookieUserscriptHealthDto(
    DateTimeOffset? LastSeenAtUtc,
    string? LastSeenKind,
    bool IsOnline,
    string? LoaderVersion,
    string LatestLoaderVersion,
    bool LoaderOutdated,
    int? ScriptRevision,
    int? ActiveScriptRevision,
    CookieClientLogHealthDto? LastClientLog,
    IReadOnlyList<CookieUserscriptCapabilityDto>? Capabilities = null,
    bool SyncRequestPending = false,
    bool PingPending = false
);
