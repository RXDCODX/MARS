namespace MARS.Platform.Infrastructure.YouTube;

/// <summary>
/// Разбор идентификатора YouTube из пользовательской ссылки.
///
/// Идентификатор нужен REST-сервису <c>MARS.YouTube</c>, который принимает только
/// канонический 11-символьный id. Ссылки приходят в разных формах, поэтому разбор
/// живёт здесь, а не в каждом резолвере.
/// </summary>
public static class YouTubeVideoId
{
    private const string WatchBaseUrl = "https://www.youtube.com/watch?v=";

    private static readonly string[] VideoPathSegments = ["embed", "shorts", "live", "v", "e"];

    /// <summary>Извлекает идентификатор из ссылки любого поддерживаемого вида.</summary>
    public static bool TryExtract(string? value, out string videoId)
    {
        videoId = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var candidate = value.Trim();

        if (IsValid(candidate))
        {
            videoId = candidate;
            return true;
        }

        if (!candidate.Contains("://", StringComparison.Ordinal))
        {
            candidate = string.Concat("https://", candidate);
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var extracted = ExtractFromUri(uri);

        if (extracted is not null && IsValid(extracted))
        {
            videoId = extracted;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Приводит ссылку к каноническому виду <c>https://www.youtube.com/watch?v=...</c>.
    /// Неподдерживаемая ссылка даёт <c>null</c>.
    /// </summary>
    public static string? Normalize(string? value) =>
        TryExtract(value, out var videoId) ? string.Concat(WatchBaseUrl, videoId) : null;

    private static string? ExtractFromUri(Uri uri)
    {
        var host = uri.Host;

        if (IsHost(host, "youtu.be"))
        {
            return FirstSegment(uri.AbsolutePath);
        }

        if (
            !IsHost(host, "youtube.com")
            && !IsHost(host, "youtube-nocookie.com")
            && !IsHost(host, "youtu.be")
        )
        {
            return null;
        }

        var segments = uri
            .AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString)
            .ToArray();

        if (segments.Length == 0)
        {
            return null;
        }

        if (string.Equals(segments[0], "watch", StringComparison.OrdinalIgnoreCase))
        {
            return ReadQueryValue(uri, "v");
        }

        if (
            segments.Length >= 2
            && VideoPathSegments.Contains(segments[0], StringComparer.OrdinalIgnoreCase)
        )
        {
            return segments[1];
        }

        return null;
    }

    private static string? FirstSegment(string absolutePath) =>
        absolutePath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString)
            .FirstOrDefault();

    private static string? ReadQueryValue(Uri uri, string name)
    {
        foreach (
            var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
        )
        {
            var separator = pair.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            if (string.Equals(pair[..separator], name, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(pair[(separator + 1)..]);
            }
        }

        return null;
    }

    private static bool IsHost(string host, string expected) =>
        string.Equals(host, expected, StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(string.Concat('.', expected), StringComparison.OrdinalIgnoreCase);

    private static bool IsValid(string candidate) =>
        candidate.Length == 11
        && candidate.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_'
        );
}
