using MARS.Platform.Infrastructure.YouTube;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Infrastructure.Services.YandexMusic;

/// <summary>
/// Резолвит трек и плейлист Яндекс.Музыки через общий yt-dlp-шлюз MARS.YouTube.
/// </summary>
public class YandexMusicResolver(IYtDlpMediaApi mediaApi, ILogger<YandexMusicResolver> logger)
{
    public async Task<BaseTrackInfo?> ResolveTrackAsync(
        string url,
        CancellationToken cancellationToken
    )
    {
        BaseTrackInfo? result = null;

        if (!string.IsNullOrWhiteSpace(url))
        {
            try
            {
                var media = await mediaApi.ResolveAsync(url, cancellationToken);
                if (media is not null)
                {
                    result = ToTrack(media, "Unknown Yandex Music Track");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Yandex Music resolve error");
            }
        }

        return result;
    }

    public async Task<BaseTrackInfo[]?> ResolvePlaylistAsync(
        string playlistUrl,
        CancellationToken cancellationToken
    )
    {
        BaseTrackInfo[]? result = null;

        if (!string.IsNullOrWhiteSpace(playlistUrl))
        {
            try
            {
                var mediaItems = await mediaApi.ResolvePlaylistAsync(
                    playlistUrl,
                    cancellationToken
                );
                result = [.. mediaItems.Select(ToTrack).OfType<BaseTrackInfo>()];
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Yandex Music resolve error");
                result = [];
            }
        }

        return result;
    }

    private static BaseTrackInfo? ToTrack(YouTubeResolvedMedia media, string fallbackTitle)
    {
        if (
            string.IsNullOrWhiteSpace(media.Id)
            || !Uri.TryCreate(media.Url, UriKind.Absolute, out var url)
        )
        {
            return null;
        }

        return new BaseTrackInfo
        {
            Id = Guid.NewGuid(),
            Url = url,
            VideoId = string.Concat("yandexmusic:", media.Id),
            TrackName = string.IsNullOrWhiteSpace(media.Title) ? fallbackTitle : media.Title,
            Authors = !string.IsNullOrWhiteSpace(media.Author) ? [media.Author] : null,
            Duration = media.Duration ?? TimeSpan.Zero,
            ArtworkUrl = Uri.TryCreate(media.ThumbnailUrl, UriKind.Absolute, out var artwork)
                ? artwork
                : null,
        };
    }

    private static BaseTrackInfo? ToTrack(YouTubeResolvedMedia media) =>
        ToTrack(media, "Unknown Yandex Music Track");
}
