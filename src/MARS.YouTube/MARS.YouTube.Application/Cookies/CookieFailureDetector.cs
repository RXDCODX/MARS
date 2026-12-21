namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Распознаёт ошибки yt-dlp, которые указывают на недействительные или
/// отсутствующие cookies: bot-check, требование входа и preview-поток.
/// </summary>
public static class CookieFailureDetector
{
    private static readonly string[] Markers =
    [
        "sign in to confirm",
        "not a bot",
        "login_required",
        "login required",
        "please sign in",
        "not logged in",
        "unauthorized",
        "authentication",
        "invalid session",
        "session expired",
        "session may be stale",
        "cookies are no longer valid",
        "cookie has expired",
        "use --cookies",
        "http error 401",
        "smart_preview",
        "preview-only",
        "preview only",
        "preview-фрагмент",
    ];

    public static bool IsCookieFailure(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && Markers.Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase));
}
