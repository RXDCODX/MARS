namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Источник cookies для очередного запуска yt-dlp.
/// </summary>
public sealed record CookieSourceResolution(CookieSourceKind Kind, string? CookiesFile);
