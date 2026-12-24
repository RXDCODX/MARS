namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Запомненный трек, на котором реальный вызов yt-dlp упал из-за cookies;
/// используется как canary-цель живой проверки.
/// </summary>
public sealed record CookieProbeTarget(
    CookieProvider Provider,
    string Target,
    int FailureCount,
    DateTimeOffset FirstFailedAtUtc,
    DateTimeOffset LastFailedAtUtc,
    DateTimeOffset? LastCheckedAtUtc,
    CookieProbeOutcome? LastCheckedOutcome = null,
    string? LastCheckedMessage = null
);
