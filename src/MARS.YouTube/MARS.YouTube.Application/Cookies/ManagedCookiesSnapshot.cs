namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Атомарный снимок состояния всех управляемых cookies.
/// </summary>
public sealed record ManagedCookiesSnapshot(
    bool DatabaseAvailable,
    string? DatabaseMessage,
    IReadOnlyList<ManagedCookieProviderState> Providers,
    bool HasManagedRows,
    bool HasUsableManagedRows,
    bool ActiveFileReady,
    bool EnvironmentFallbackConfigured,
    string? EnvironmentCookiesFile
);
