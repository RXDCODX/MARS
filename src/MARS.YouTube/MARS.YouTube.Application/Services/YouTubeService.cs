using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel.Observability;
using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Прикладные сценарии шлюза: валидация запроса, адреса YouTube и маппинг
/// результатов yt-dlp в REST-контракт.
/// </summary>
public sealed class YouTubeService(
    IYtDlpRunner runner,
    IYouTubeStatusSource statusSource,
    IBusinessActivityLogger businessActivity,
    YouTubeSearchCache? searchCache = null
) : IYouTubeService
{
    private const int DefaultSearchLimit = 10;
    private const int MaxSearchLimit = 50;
    private const int MaxPlaylistVideosLimit = 500;

    private readonly YouTubeSearchCache _searchCache =
        searchCache ?? new YouTubeSearchCache(TimeProvider.System);

    public async Task<IReadOnlyList<YouTubeSearchItemDto>> SearchAsync(
        string query,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var normalizedQuery = RequireQuery(query);
        var normalizedLimit = Clamp(limit, 1, MaxSearchLimit, DefaultSearchLimit);
        var cached = _searchCache.Get(normalizedQuery, normalizedLimit);

        if (cached is not null)
        {
            return cached;
        }

        var items = await runner.SearchAsync(normalizedQuery, normalizedLimit, cancellationToken);
        var mapped = items
            .Select(item => new YouTubeSearchItemDto(
                item.VideoId,
                item.Title,
                item.Author,
                item.DurationSeconds,
                item.ThumbnailUrl,
                YouTubeUrls.Watch(item.VideoId)
            ))
            .ToList();
        _searchCache.Set(normalizedQuery, normalizedLimit, mapped);

        return mapped;
    }

    public async Task<YouTubeVideoDto> GetVideoAsync(
        string videoId,
        CancellationToken cancellationToken
    )
    {
        var video = await runner.FetchVideoAsync(videoId, cancellationToken);

        return new YouTubeVideoDto(
            video.VideoId,
            video.Title,
            video.Author,
            video.DurationSeconds,
            video.ThumbnailUrl,
            YouTubeUrls.Watch(video.VideoId),
            video.IsLive
        );
    }

    public async Task<YouTubeFormatsDto> GetFormatsAsync(
        string videoId,
        CancellationToken cancellationToken
    )
    {
        var video = await runner.FetchVideoAsync(videoId, cancellationToken);

        return new YouTubeFormatsDto(
            video.Formats.Where(format => format.IsAudioOnly).Select(MapFormat).ToList(),
            video.Formats.Where(format => !format.IsAudioOnly).Select(MapFormat).ToList()
        );
    }

    public async Task<YouTubeMediaFile> DownloadAsync(
        string videoId,
        YouTubeDownloadKind kind,
        int maxHeight,
        string? formatId,
        bool withAudio,
        CancellationToken cancellationToken
    )
    {
        var request = new YtDlpDownloadRequest(
            videoId,
            kind,
            maxHeight,
            formatId,
            withAudio,
            FastRetry: true
        );
        try
        {
            var result = await runner.DownloadAsync(request, cancellationToken);
            var media = new YouTubeMediaFile(
                result.FilePath,
                result.DirectoryPath,
                ResolveContentType(result.FilePath, kind),
                videoId,
                result.FormatId,
                result.Title
            );
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "youtube",
                    Action = "media-downloaded",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "service",
                    ActorDisplayName = "MARS.YouTube",
                    SubjectType = "video",
                    SubjectId = videoId,
                    Summary = "скачал медиа YouTube",
                }
            );
            return media;
        }
        catch (Exception ex)
        {
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "youtube",
                    Action = "media-downloaded",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.YouTube",
                    SubjectType = "video",
                    SubjectId = videoId,
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось скачать медиа YouTube",
                },
                ex
            );
            throw;
        }
    }

    public async Task<IReadOnlyList<YouTubePlaylistItemDto>> SearchPlaylistsAsync(
        string query,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var normalizedQuery = RequireQuery(query);
        var normalizedLimit = Clamp(limit, 1, MaxSearchLimit, DefaultSearchLimit);
        var items = await runner.SearchPlaylistsAsync(
            normalizedQuery,
            normalizedLimit,
            cancellationToken
        );

        return items
            .Select(item => new YouTubePlaylistItemDto(
                item.PlaylistId,
                item.Title,
                item.Author,
                YouTubeUrls.Playlist(item.PlaylistId)
            ))
            .ToList();
    }

    public async Task<IReadOnlyList<YouTubeSearchItemDto>> GetPlaylistVideosAsync(
        string playlistUrl,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var normalizedUrl = RequireYouTubeUrl(playlistUrl);
        var normalizedLimit = Clamp(limit, 1, MaxPlaylistVideosLimit, 200);
        var items = await runner.GetPlaylistVideosAsync(
            normalizedUrl,
            normalizedLimit,
            cancellationToken
        );

        return items
            .Select(item => new YouTubeSearchItemDto(
                item.VideoId,
                item.Title,
                item.Author,
                item.DurationSeconds,
                item.ThumbnailUrl,
                YouTubeUrls.Watch(item.VideoId)
            ))
            .ToList();
    }

    public async Task<YtDlpMediaDto> ResolveMediaAsync(
        string url,
        CancellationToken cancellationToken
    )
    {
        var normalizedUrl = RequireSupportedMediaUrl(url);
        var media = await runner.FetchMediaAsync(normalizedUrl, cancellationToken);

        return new YtDlpMediaDto(
            media.VideoId,
            media.Title,
            media.Author,
            media.DurationSeconds,
            media.ThumbnailUrl,
            media.Url ?? normalizedUrl,
            media.IsLive
        );
    }

    public async Task<IReadOnlyList<YtDlpPlaylistItemDto>> ResolveMediaPlaylistAsync(
        string url,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var normalizedUrl = RequireSupportedMediaUrl(url);
        var normalizedLimit = Clamp(limit, 1, MaxPlaylistVideosLimit, 200);
        var items = await runner.FetchMediaPlaylistAsync(
            normalizedUrl,
            normalizedLimit,
            cancellationToken
        );

        return
        [
            .. items.Select(item => new YtDlpPlaylistItemDto(
                item.VideoId,
                item.Title,
                item.Author,
                item.DurationSeconds,
                item.ThumbnailUrl,
                item.Url ?? string.Empty
            )),
        ];
    }

    public async Task<YouTubeMediaFile> DownloadMediaAsync(
        string url,
        YouTubeDownloadKind kind,
        int maxHeight,
        string? formatId,
        bool withAudio,
        CancellationToken cancellationToken
    )
    {
        var normalizedUrl = RequireSupportedMediaUrl(url);
        var request = new YtDlpDownloadRequest(
            normalizedUrl,
            kind,
            maxHeight,
            formatId,
            withAudio,
            SourceUrl: normalizedUrl
        );
        var result = await runner.DownloadAsync(request, cancellationToken);
        var media = new YouTubeMediaFile(
            result.FilePath,
            result.DirectoryPath,
            ResolveContentType(result.FilePath, kind),
            normalizedUrl,
            result.FormatId,
            result.Title
        );
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "youtube",
                Action = "media-downloaded",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "service",
                ActorDisplayName = "MARS.YouTube",
                SubjectType = "media",
                SubjectId = normalizedUrl,
                Summary = "скачал медиа по ссылке",
            }
        );
        return media;
    }

    public YouTubeStatusDto GetStatus()
    {
        var status = statusSource.GetStatus();

        return new YouTubeStatusDto(
            string.IsNullOrWhiteSpace(status.YtDlpVersion) ? "unavailable" : status.YtDlpVersion,
            status.UpdateChannel,
            status.LastUpdateCheckUtc,
            status.LastUpdatedUtc,
            status.ProxyConfigured,
            status.CookiesConfigured
        );
    }

    private static YouTubeFormatDto MapFormat(YtDlpFormat format) =>
        new(
            format.FormatId,
            format.Container,
            format.BitsPerSecond,
            format.Width,
            format.Height,
            format.IsAudioOnly,
            format.HasAudio,
            format.HasVideo
        );

    private static string RequireQuery(string query)
    {
        var normalized = query.Trim();

        if (normalized.Length == 0)
        {
            throw new ArgumentException("query must not be empty", nameof(query));
        }

        return normalized;
    }

    private static string RequireYouTubeUrl(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            throw new ArgumentException("url must be an absolute URL", nameof(url));
        }

        var isHttp = IsHttp(uri);
        var host = uri.Host;
        var isYouTube =
            host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase)
            || host.Equals("youtube.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".youtube.com", StringComparison.OrdinalIgnoreCase);

        if (!isHttp || !isYouTube)
        {
            throw new ArgumentException("url must point to YouTube", nameof(url));
        }

        return uri.AbsoluteUri;
    }

    private static string RequireSupportedMediaUrl(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || !IsHttp(uri))
        {
            throw new ArgumentException("url must be an absolute HTTP(S) URL", nameof(url));
        }

        var host = uri.Host;
        var isYouTube =
            host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase)
            || host.Equals("youtube.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".youtube.com", StringComparison.OrdinalIgnoreCase);
        var isSoundCloud =
            host.Equals("soundcloud.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".soundcloud.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("snd.sc", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".snd.sc", StringComparison.OrdinalIgnoreCase);
        var isYandexMusic = YouTubeUrls.IsYandexMusicHost(host);

        if (!isYouTube && !isSoundCloud && !isYandexMusic)
        {
            throw new ArgumentException(
                "url must point to YouTube, SoundCloud or Yandex Music",
                nameof(url)
            );
        }

        return uri.AbsoluteUri;
    }

    private static bool IsHttp(Uri uri) =>
        string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
        || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

    private static int Clamp(int value, int min, int max, int fallback)
    {
        if (value <= 0)
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }

    private static string ResolveContentType(string filePath, YouTubeDownloadKind kind)
    {
        var extension = Path.GetExtension(filePath).ToLowerInvariant();

        return (kind, extension) switch
        {
            (YouTubeDownloadKind.Audio, ".m4a") => "audio/mp4",
            (YouTubeDownloadKind.Audio, ".flac") => "audio/flac",
            (YouTubeDownloadKind.Audio, ".mp3") => "audio/mpeg",
            (YouTubeDownloadKind.Audio, ".opus") => "audio/ogg",
            (YouTubeDownloadKind.Audio, ".ogg") => "audio/ogg",
            (YouTubeDownloadKind.Audio, ".webm") => "audio/webm",
            (YouTubeDownloadKind.Audio, _) => "audio/mp4",
            (YouTubeDownloadKind.Video, ".webm") => "video/webm",
            (YouTubeDownloadKind.Video, ".mkv") => "video/x-matroska",
            _ => "video/mp4",
        };
    }
}
