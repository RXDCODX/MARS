namespace MARS.YouTube.Application.Services;

/// <summary>
/// Канонические адреса YouTube, которые сервис передаёт yt-dlp.
/// </summary>
public static class YouTubeUrls
{
    public const string WatchBase = "https://www.youtube.com/watch?v=";
    public const string PlaylistBase = "https://www.youtube.com/playlist?list=";

    /// <summary>Параметр <c>sp</c> фильтра «только плейлисты» в поиске YouTube.</summary>
    public const string PlaylistSearchFilter = "EgIQAw%253D%253D";

    public static string Watch(string videoId) => WatchBase + videoId;

    public static string Playlist(string playlistId) => PlaylistBase + playlistId;

    public static string PlaylistSearch(string query) =>
        $"https://www.youtube.com/results?search_query={Uri.EscapeDataString(query)}&sp={PlaylistSearchFilter}";

    public static bool IsYouTubeHost(string host) =>
        host.Equals("youtube.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".youtube.com", StringComparison.OrdinalIgnoreCase)
        || host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase);

    public static bool IsYouTubeUrl(string url) =>
        Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
        && (
            string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        )
        && IsYouTubeHost(uri.Host);

    public static bool IsYandexMusicHost(string host) =>
        host.Equals("music.yandex.ru", StringComparison.OrdinalIgnoreCase)
        || host.Equals("music.yandex.com", StringComparison.OrdinalIgnoreCase)
        || host.Equals("music.yandex.kz", StringComparison.OrdinalIgnoreCase)
        || host.Equals("music.yandex.by", StringComparison.OrdinalIgnoreCase)
        || host.Equals("music.yandex.ua", StringComparison.OrdinalIgnoreCase);

    public static bool IsYandexMusicUrl(string url) =>
        Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
        && (
            string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        )
        && IsYandexMusicHost(uri.Host);
}
