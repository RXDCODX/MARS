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
    string? EnvironmentCookiesFile,
    IReadOnlyDictionary<CookieProvider, int> ProbeTargetCounts
)
{
    public bool HasActiveCookies(CookieProvider provider)
    {
        if (HasManagedRows)
        {
            return ActiveFileReady
                && Providers.Any(item =>
                    item.Provider == provider && item.HasManagedJar && item.IsDecryptable
                );
        }

        return EnvironmentFallbackConfigured;
    }
}
