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
}
