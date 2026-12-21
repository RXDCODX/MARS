namespace MARS.YouTube.Api.Rest.RateLimiting;

/// <summary>
/// Настройки частоты открытых эндпоинтов cookies.
/// </summary>
public sealed class CookieRateLimitOptions
{
    private const string SectionName = "CookieRateLimiting";

    public int SyncPermitLimit { get; set; } = 30;

    public int ClientLogPermitLimit { get; set; } = 60;

    public int WindowSeconds { get; set; } = 60;
}
