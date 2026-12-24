namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Результат живой проверки cookies через yt-dlp.
/// </summary>
public sealed record CookieProbeResult(
    CookieProbeOutcome Outcome,
    string Message,
    CookieProbeStage? Stage = null,
    string? FailedTarget = null
);
