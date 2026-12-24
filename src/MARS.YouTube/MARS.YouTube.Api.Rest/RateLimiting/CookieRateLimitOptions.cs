using static MARS.Shared.Constants.YouTube.CookieRateLimitOptionsConstants;

namespace MARS.YouTube.Api.Rest.RateLimiting;

/// <summary>
/// Настройки частоты открытых эндпоинтов cookies.
/// </summary>
public sealed class CookieRateLimitOptions
{
    public int SyncPermitLimit { get; set; } = 30;

    public int ClientLogPermitLimit { get; set; } = 60;

    public int HeartbeatPermitLimit { get; set; } = 120;

    public int WindowSeconds { get; set; } = 60;
}
