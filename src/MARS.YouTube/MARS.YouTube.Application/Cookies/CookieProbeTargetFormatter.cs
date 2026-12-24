using MARS.Shared.Contracts.YouTube.Rest;

namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Готовит безопасное отображение цели проверки cookies: без query, fragment,
/// userinfo и порта; сырой URL наружу не возвращается.
/// </summary>
public static class CookieProbeTargetFormatter
{
    private const int MaxLabelLength = 100;
    private const string InvalidTargetLabel = "Некорректная цель";

    private static readonly HashSet<string> YandexMusicHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "music.yandex.ru",
        "music.yandex.com",
        "music.yandex.kz",
        "music.yandex.by",
        "music.yandex.ua",
    };

    public static CookieProbeTargetRefDto Format(string? target)
    {
        if (
            string.IsNullOrWhiteSpace(target)
            || !Uri.TryCreate(target.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrWhiteSpace(uri.Host)
        )
        {
            return new CookieProbeTargetRefDto(InvalidTargetLabel, null);
        }

        var host = uri.Host.ToLowerInvariant();
        var path = SanitizePath(uri.AbsolutePath);
        var label = Truncate(host + path);

        return new CookieProbeTargetRefDto(label, BuildSafeUrl(uri, host, path));
    }

    private static string? BuildSafeUrl(Uri uri, string host, string path)
    {
        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        if (YandexMusicHosts.Contains(host))
        {
            return $"https://{host}{path}";
        }

        if (host == "youtu.be" || host == "www.youtu.be")
        {
            var videoId = ExtractYouTubeShortId(path);

            return videoId is null ? null : BuildYouTubeWatchUrl(videoId);
        }

        if (host == "youtube.com" || host.EndsWith(".youtube.com", StringComparison.Ordinal))
        {
            if (!string.Equals(path, "/watch", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var videoId = ExtractYouTubeWatchId(uri.Query);

            return videoId is null ? null : BuildYouTubeWatchUrl(videoId);
        }

        return null;
    }

    private static string BuildYouTubeWatchUrl(string videoId) =>
        $"https://www.youtube.com/watch?v={videoId}";

    private static string? ExtractYouTubeShortId(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

        return segments.Length == 1 && IsYouTubeVideoId(segments[0]) ? segments[0] : null;
    }

    private static string? ExtractYouTubeWatchId(string query)
    {
        if (string.IsNullOrEmpty(query))
        {
            return null;
        }

        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');

            if (separator <= 0)
            {
                continue;
            }

            var name = Uri.UnescapeDataString(pair[..separator]);

            if (!string.Equals(name, "v", StringComparison.Ordinal))
            {
                continue;
            }

            var value = Uri.UnescapeDataString(pair[(separator + 1)..]);

            return IsYouTubeVideoId(value) ? value : null;
        }

        return null;
    }

    private static bool IsYouTubeVideoId(string value) =>
        value.Length == 11
        && value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character == '_' || character == '-'
        );

    private static string SanitizePath(string path)
    {
        var cleaned = new string(
            path.Select(character => char.IsControl(character) ? ' ' : character).ToArray()
        );

        return cleaned.Length == 0 ? "/" : cleaned;
    }

    private static string Truncate(string value) =>
        value.Length <= MaxLabelLength ? value : value[..(MaxLabelLength - 1)] + "…";
}
