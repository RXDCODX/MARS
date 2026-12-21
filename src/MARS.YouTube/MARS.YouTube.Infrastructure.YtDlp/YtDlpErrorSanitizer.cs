using System.Text.RegularExpressions;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;

namespace MARS.YouTube.Infrastructure.YtDlp;

/// <summary>
/// Готовит stderr yt-dlp к показу в ProblemDetails: убирает пути cookies,
/// адрес прокси, учётные данные, query-параметры подписанных ссылок и сами
/// googlevideo-адреса, оставляя короткий хвост сообщения.
/// </summary>
/// <remarks>
/// Ссылки на googlevideo несут подпись и срок действия (<c>expire</c>,
/// <c>token</c>, <c>sig</c>). Такая ссылка в тексте ошибки — это утечка
/// временного доступа, даже если сам запрос уже не удался.
/// </remarks>
public static partial class YtDlpErrorSanitizer
{
    private const int MaxLength = 800;

    public static string Sanitize(
        string standardError,
        YouTubeOptions options,
        params string[] additionalSecrets
    )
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

        text = text.Replace(
            options.ActiveManagedCookiesFile,
            "<cookies>",
            StringComparison.Ordinal
        );
        text = text.Replace(options.PrivateCookiesDirectory, "<cookies>", StringComparison.Ordinal);

        foreach (var secret in additionalSecrets)
        {
            if (!string.IsNullOrWhiteSpace(secret))
            {
                text = text.Replace(secret, "<cookies>", StringComparison.Ordinal);
            }
        }

        if (options.HasProxy)
        {
            text = text.Replace(options.ProxyUrl.Trim(), "<proxy>", StringComparison.Ordinal);
        }

        text = CookiesArgument().Replace(text, "--cookies <cookies>");
        text = CookiesPathRemainder().Replace(text, "<cookies>");
        text = GoogleVideoUrl().Replace(text, "<url>");
        text = CredentialsInUrl().Replace(text, "${scheme}://<credentials>@");
        text = QueryString().Replace(text, string.Empty);
        text = CollapseWhitespace().Replace(text, " ").Trim();

        if (text.Length > MaxLength)
        {
            text = "…" + text[^MaxLength..];
        }

        return text;
    }

    [GeneratedRegex(@"--cookies\s+\S+")]
    private static partial Regex CookiesArgument();

    [GeneratedRegex(@"<cookies>[\\/][^\s""']*")]
    private static partial Regex CookiesPathRemainder();

    [GeneratedRegex(@"https?://[^\s""']*googlevideo[^\s""']*", RegexOptions.IgnoreCase)]
    private static partial Regex GoogleVideoUrl();

    [GeneratedRegex(@"(?<scheme>https?|socks5h?|socks4)://[^/\s@]+@")]
    private static partial Regex CredentialsInUrl();

    /// <summary>Подпись и срок действия живут в query: <c>?token=…&amp;expire=…</c>.</summary>
    [GeneratedRegex(@"\?[^\s""'<>]+")]
    private static partial Regex QueryString();

    [GeneratedRegex(@"\s+")]
    private static partial Regex CollapseWhitespace();
}
