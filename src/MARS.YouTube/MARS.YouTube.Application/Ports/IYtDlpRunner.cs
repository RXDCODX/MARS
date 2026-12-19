using MARS.YouTube.Application.Models;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Выполнение yt-dlp и разбор его JSON-ответов.
/// </summary>
public interface IYtDlpRunner
{
    Task<YtDlpVideoInfo> FetchVideoAsync(string videoId, CancellationToken cancellationToken);

    Task<IReadOnlyList<YtDlpSearchItem>> SearchAsync(
        string query,
        int limit,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<YtDlpPlaylistItem>> SearchPlaylistsAsync(
        string query,
        int limit,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<YtDlpSearchItem>> GetPlaylistVideosAsync(
        string playlistUrl,
        int limit,
        CancellationToken cancellationToken
    );

    Task<YtDlpVideoInfo> FetchMediaAsync(string url, CancellationToken cancellationToken);

    Task<IReadOnlyList<YtDlpSearchItem>> FetchMediaPlaylistAsync(
        string url,
        int limit,
        CancellationToken cancellationToken
    );

    Task<YtDlpDownloadResult> DownloadAsync(
        YtDlpDownloadRequest request,
        CancellationToken cancellationToken
    );
}
