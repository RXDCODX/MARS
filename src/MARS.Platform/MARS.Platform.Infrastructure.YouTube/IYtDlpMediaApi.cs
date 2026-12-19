namespace MARS.Platform.Infrastructure.YouTube;

/// <summary>
/// URL-сценарии сервиса <c>MARS.YouTube</c>: метаданные и аудио произвольной
/// поддерживаемой yt-dlp ссылки (SoundCloud, YouTube).
/// </summary>
public interface IYtDlpMediaApi
{
    Task<YouTubeResolvedMedia?> ResolveAsync(
        string url,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<YouTubeResolvedMedia>> ResolvePlaylistAsync(
        string url,
        CancellationToken cancellationToken = default
    );

    Task<YouTubeDownloadedAudio> DownloadAudioAsync(
        string url,
        string filePath,
        CancellationToken cancellationToken = default
    );
}
