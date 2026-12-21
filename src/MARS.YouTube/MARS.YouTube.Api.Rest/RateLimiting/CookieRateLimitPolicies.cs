namespace MARS.YouTube.Api.Rest.RateLimiting;

/// <summary>
/// Имена ограничителей частоты для открытых эндпоинтов userscript.
/// </summary>
public static class CookieRateLimitPolicies
{
    public const string Sync = "youtube-cookies-sync";
    public const string ClientLog = "youtube-cookies-client-log";
}
