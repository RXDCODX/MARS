using System.Text.RegularExpressions;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;

namespace MARS.YouTube.Infrastructure.YtDlp;

/// <summary>
/// Готовит stderr yt-dlp к показу в ProblemDetails: убирает пути cookies,
/// адрес прокси и учётные данные, оставляя короткий хвост сообщения.
/// </summary>
public static partial class YtDlpErrorSanitizer
{
    private const int MaxLength = 800;

    public static string Sanitize(string standardError, YouTubeOptions options)
    {
        if (string.IsNullOrWhiteSpace(standardError))
        {
            return "yt-dlp exited with a non-zero code and produced no error output.";
        }

        var text = standardError;

        if (options.HasCookies)
        {
            text = text.Replace(options.CookiesFile.Trim(), "<cookies>", StringComparison.Ordinal);
        }

        if (options.HasProxy)
        {
            text = text.Replace(options.ProxyUrl.Trim(), "<proxy>", StringComparison.Ordinal);
        }

        text = CookiesArgument().Replace(text, "--cookies <cookies>");
        text = CredentialsInUrl().Replace(text, "${scheme}://<credentials>@");
        text = CollapseWhitespace().Replace(text, " ").Trim();

        if (text.Length > MaxLength)
        {
            text = "…" + text[^MaxLength..];
        }

        return text;
    }

    [GeneratedRegex(@"--cookies\s+\S+")]
    private static partial Regex CookiesArgument();

    [GeneratedRegex(@"(?<scheme>https?|socks5h?|socks4)://[^/\s@]+@")]
    private static partial Regex CredentialsInUrl();

    [GeneratedRegex(@"\s+")]
    private static partial Regex CollapseWhitespace();
}
