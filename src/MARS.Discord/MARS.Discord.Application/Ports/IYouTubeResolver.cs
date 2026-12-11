using MARS.Platform.Infrastructure.YouTube;

namespace MARS.Discord.Application.Ports;

/// <summary>
/// Поиск и скачивание с YouTube для Discord.
/// </summary>
/// <remarks>
/// Работа с сетью и yt-dlp вынесена в сервис <c>MARS.YouTube</c>: резолвер
/// зависит только от <see cref="IYouTubeApi"/>, поэтому его тесты не ходят в
/// сеть и проверяют выбор трека, а не скачивание видео.
/// </remarks>
public interface IYouTubeResolver
{
    Task<BaseTrackInfo[]> SearchTracksAsync(string query, int maxResults, CancellationToken ct);

    Task<BaseTrackInfo?> ResolveVideoAsync(string url, CancellationToken ct);

    Task<string?> DownloadBestAudioStreamAsync(
        BaseTrackInfo track,
        string outputDirectory,
        CancellationToken ct
    );

    string? GetVideoId(BaseTrackInfo track);
}
