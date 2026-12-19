using MARS.Shared.Contracts.YouTube.Rest;
using MARS.YouTube.Application.Models;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Сценарии YouTube-шлюза поверх yt-dlp.
/// </summary>
public interface IYouTubeService
{
    Task<IReadOnlyList<YouTubeSearchItemDto>> SearchAsync(
        string query,
        int limit,
        CancellationToken cancellationToken
    );

    Task<YouTubeVideoDto> GetVideoAsync(string videoId, CancellationToken cancellationToken);

    Task<YouTubeFormatsDto> GetFormatsAsync(string videoId, CancellationToken cancellationToken);

    Task<YouTubeMediaFile> DownloadAsync(
        string videoId,
        YouTubeDownloadKind kind,
        int maxHeight,
        string? formatId,
        bool withAudio,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<YouTubePlaylistItemDto>> SearchPlaylistsAsync(
        string query,
        int limit,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<YouTubeSearchItemDto>> GetPlaylistVideosAsync(
        string playlistUrl,
        int limit,
        CancellationToken cancellationToken
    );

    Task<YtDlpMediaDto> ResolveMediaAsync(string url, CancellationToken cancellationToken);

    Task<IReadOnlyList<YtDlpPlaylistItemDto>> ResolveMediaPlaylistAsync(
        string url,
        int limit,
        CancellationToken cancellationToken
    );

    Task<YouTubeMediaFile> DownloadMediaAsync(
        string url,
        YouTubeDownloadKind kind,
        int maxHeight,
        string? formatId,
        bool withAudio,
        CancellationToken cancellationToken
    );

    YouTubeStatusDto GetStatus();
}
