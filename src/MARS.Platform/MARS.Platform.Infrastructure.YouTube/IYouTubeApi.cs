namespace MARS.Platform.Infrastructure.YouTube;

/// <summary>
/// Поверхность YouTube, которой пользуется резолвер.
///
/// Работа с сетью и yt-dlp осталась в сервисе <c>MARS.YouTube</c>; клиент по
/// интерфейсу только передаёт параметры и разбирает ответы. Поэтому резолверы и
/// тесты не зависят от конкретного HTTP-клиента.
/// </summary>
public interface IYouTubeApi
{
    Task<IReadOnlyList<YouTubePlaylistInfo>> SearchPlaylistsAsync(
        string query,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<YouTubeVideoInfo>> SearchVideosAsync(
        string query,
        int maxResults,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<YouTubeVideoInfo>> GetPlaylistVideosAsync(
        string playlistUrl,
        CancellationToken cancellationToken = default
    );

    Task<YouTubeVideoInfo?> GetVideoAsync(
        string videoUrlOrId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Аудиопотоки видео: отбор лучшего остаётся у резолвера, библиотека только
    /// отдаёт список.
    /// </summary>
    Task<IReadOnlyList<YouTubeAudioStream>> GetAudioStreamsAsync(
        string videoId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<YouTubeVideoStream>> GetVideoStreamsAsync(
        string videoId,
        CancellationToken cancellationToken = default
    );

    Task DownloadAsync(
        string videoId,
        YouTubeAudioStream stream,
        string filePath,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Скачивает выбранный видеопоток в <paramref name="filePath"/> и возвращает
    /// фактический контейнер файла (mp4/mkv/webm), чтобы URL и MIME совпадали с
    /// байтами. <c>null</c> — сервис не сообщил контейнер.
    /// </summary>
    Task<string?> DownloadVideoAsync(
        string videoId,
        YouTubeVideoStream stream,
        string filePath,
        CancellationToken cancellationToken = default
    );
}
