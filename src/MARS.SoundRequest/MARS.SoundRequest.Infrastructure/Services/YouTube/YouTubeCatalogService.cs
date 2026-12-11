using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.YouTube;
using MARS.SoundRequest.Application.Models;
using Microsoft.Extensions.Logging;

namespace MARS.SoundRequest.Infrastructure.Services.YouTube;

/// <summary>
/// Поиск YouTube и состояние RAM-кеша для REST-формы SoundRequest.
/// </summary>
/// <remarks>
/// Сервис не запускает yt-dlp сам: поиск идёт через <c>MARS.YouTube</c>, а кеш —
/// через gRPC MediaStorage. Обе зависимости заменяемы, поэтому REST-тесты не
/// ходят в сеть.
/// </remarks>
public sealed class YouTubeCatalogService(
    IYouTubeApi youTubeApi,
    IMarsGrpcClient grpcClient,
    ILogger<YouTubeCatalogService> logger
)
{
    private const int MaxSearchResults = 50;

    public async Task<IReadOnlyList<YouTubeSearchResultDto>> SearchAsync(
        string query,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        IReadOnlyList<YouTubeSearchResultDto> result = [];

        if (!string.IsNullOrWhiteSpace(query))
        {
            var effectiveLimit = Math.Clamp(limit, 1, MaxSearchResults);
            var videos = await youTubeApi.SearchVideosAsync(
                query.Trim(),
                effectiveLimit,
                cancellationToken
            );

            result = [.. videos.Select(ToSearchResult)];
        }

        return result;
    }

    public async Task<YouTubeCacheStatusDto> GetCacheStatusAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        var result = new YouTubeCacheStatusDto { VideoId = videoId ?? string.Empty };

        if (!string.IsNullOrWhiteSpace(videoId))
        {
            var info = await grpcClient.MediaStorage.GetYouTubeCacheStatusAsync(
                videoId,
                cancellationToken
            );

            if (info is not null)
            {
                result = new YouTubeCacheStatusDto
                {
                    VideoId = info.VideoId,
                    Status = info.Status,
                    MediaUrl = info.MediaUrl,
                    MediaKind = info.MediaKind,
                    FailureReason = info.FailureReason,
                };
            }
        }
        else
        {
            logger.LogDebug("Запрошен статус кеша с пустым videoId");
        }

        return result;
    }

    private static YouTubeSearchResultDto ToSearchResult(YouTubeVideoInfo video) =>
        new()
        {
            VideoId = video.Id,
            Title = video.Title,
            Author = video.Author ?? string.Empty,
            DurationSeconds = video.Duration?.TotalSeconds ?? 0,
            ThumbnailUrl = video.ThumbnailUrl ?? string.Empty,
            Url = video.Url,
        };
}
