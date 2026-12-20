namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Результат разбора и фильтрации загружаемого Netscape-файла cookies.
/// </summary>
public sealed record CookieParseResult(
    bool Success,
    IReadOnlyList<ParsedCookie> Cookies,
    string? Error
)
{
    public static CookieParseResult Ok(IReadOnlyList<ParsedCookie> cookies) =>
        new(true, cookies, null);

    public static CookieParseResult Fail(string error) => new(false, [], error);
}
