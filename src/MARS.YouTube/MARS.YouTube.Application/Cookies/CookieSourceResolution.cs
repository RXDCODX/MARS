namespace MARS.YouTube.Application.Cookies;

public enum CookieSourceKind
{
    None,
    Managed,
    Environment,
    Unavailable,
}

/// <summary>
/// Источник cookies для очередного запуска yt-dlp.
/// </summary>
public sealed record CookieSourceResolution(CookieSourceKind Kind, string? CookiesFile);
