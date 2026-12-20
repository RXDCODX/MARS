namespace MARS.YouTube.Application.Cookies;

public enum CookieProbeOutcome
{
    Verified,
    Rejected,
    Unavailable,
}

/// <summary>
/// Результат живой проверки cookies через yt-dlp.
/// </summary>
public sealed record CookieProbeResult(CookieProbeOutcome Outcome, string Message);
