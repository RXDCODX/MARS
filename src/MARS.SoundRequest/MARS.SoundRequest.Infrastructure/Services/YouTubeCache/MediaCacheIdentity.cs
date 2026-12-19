using MARS.Platform.Infrastructure.YouTube;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>
/// Единое сопоставление трека с ключом локального кеша и URL источника.
/// </summary>
/// <remarks>
/// YouTube-треки хранят 11-символьный id, SoundCloud — <c>soundcloud:{id}</c>.
/// Ключ кеша должен проходить проверку сегмента URL, поэтому SoundCloud
/// получает производный ключ <c>sc-{id}</c>; старые записи БД не меняются.
/// </remarks>
public static class MediaCacheIdentity
{
    public const string SoundCloudIdPrefix = "soundcloud:";

    public static bool IsSoundCloudTrack(BaseTrackInfo? track) =>
        track is not null
        && track.VideoId is not null
        && track.VideoId.StartsWith(SoundCloudIdPrefix, StringComparison.OrdinalIgnoreCase);

    public static bool TryGetCacheTarget(
        BaseTrackInfo? track,
        out string cacheKey,
        out string sourceUrl,
        out bool isSoundCloud
    )
    {
        cacheKey = string.Empty;
        sourceUrl = string.Empty;
        isSoundCloud = false;

        if (track is null)
        {
            return false;
        }

        if (
            !string.IsNullOrWhiteSpace(track.VideoId)
            && YouTubeVideoId.TryExtract(track.VideoId, out var youtubeId)
        )
        {
            cacheKey = youtubeId;
            sourceUrl = string.Concat(YouTubeVideoId.WatchBaseUrl, youtubeId);
            return true;
        }

        if (IsSoundCloudTrack(track))
        {
            var sourceId = track.VideoId![SoundCloudIdPrefix.Length..].Trim();
            if (
                sourceId.Length > 0
                && Uri.TryCreate(track.Url?.ToString(), UriKind.Absolute, out var uri)
            )
            {
                cacheKey = BuildSoundCloudCacheKey(sourceId);
                sourceUrl = uri.AbsoluteUri;
                isSoundCloud = true;
                return true;
            }
        }

        if (track.Url is not null && YouTubeVideoId.TryExtract(track.Url.ToString(), out youtubeId))
        {
            cacheKey = youtubeId;
            sourceUrl = string.Concat(YouTubeVideoId.WatchBaseUrl, youtubeId);
            return true;
        }

        return false;
    }

    public static bool MatchesCacheKey(BaseTrackInfo? track, string cacheKey)
    {
        return TryGetCacheTarget(track, out var candidate, out _, out _)
            && string.Equals(candidate, cacheKey, StringComparison.Ordinal);
    }

    private static string BuildSoundCloudCacheKey(string sourceId)
    {
        var safeId = new string(
            sourceId
                .Where(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-')
                .ToArray()
        );

        if (safeId.Length == 0)
        {
            safeId = Convert
                .ToHexString(
                    System.Security.Cryptography.SHA256.HashData(
                        System.Text.Encoding.UTF8.GetBytes(sourceId)
                    )
                )
                .ToLowerInvariant()[..16];
        }

        var key = string.Concat("sc-", safeId);
        return key.Length <= 64 ? key : key[..64];
    }
}
