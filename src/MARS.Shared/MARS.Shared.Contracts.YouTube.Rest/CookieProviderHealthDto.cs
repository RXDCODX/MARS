namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Здоровье cookies одного провайдера.
/// </summary>
public sealed record CookieProviderHealthDto(
    string Provider,
    string Verdict,
    string Summary,
    string? ActionHint,
    CookieUserscriptHealthDto Userscript,
    CookieBackendHealthDto Backend,
    CookieSyncHealthDto? LastSync,
    CookieProbeHealthDto Probe,
    CookieTracksHealthDto Tracks
);
