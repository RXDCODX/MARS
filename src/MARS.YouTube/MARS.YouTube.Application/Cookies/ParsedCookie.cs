namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Нормализованная строка Netscape cookies.txt.
/// </summary>
public sealed record ParsedCookie(
    string Domain,
    bool HttpOnly,
    bool IncludeSubdomains,
    string Path,
    bool Secure,
    long ExpirationUnixSeconds,
    string Name,
    string Value
);
