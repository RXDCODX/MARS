using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Constants.YouTube;
using static MARS.Shared.Constants.SoundRequest.MediaCacheIdentityConstants;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>
/// Единое сопоставление трека с ключом локального кеша и URL источника.
/// </summary>
/// <remarks>
/// YouTube-треки хранят 11-символьный id, SoundCloud — <c>soundcloud:{id}</c>,
/// Яндекс.Музыка — <c>yandexmusic:{id}</c>, Spotify — <c>spotify:{id}</c>
/// (звук играется с найденного YouTube-видео, оно в <c>Url</c>). Ключ кеша
/// должен проходить проверку сегмента URL, поэтому аудио-источники получают
/// производный ключ <c>sc-{id}</c>, <c>ym-{id}</c> и <c>sp-{id}</c>; старые
/// записи БД не меняются.
/// </remarks>
public static class MediaCacheIdentity
{
    public static bool IsSoundCloudTrack(BaseTrackInfo? track) =>
        HasIdPrefix(track, SoundCloudIdPrefix);

    public static bool IsYandexMusicTrack(BaseTrackInfo? track) =>
        HasIdPrefix(track, YandexMusicIdPrefix);

    public static bool IsSpotifyTrack(BaseTrackInfo? track) => HasIdPrefix(track, SpotifyIdPrefix);

    public static bool IsAudioOnlyTrack(BaseTrackInfo? track) =>
        IsSoundCloudTrack(track) || IsYandexMusicTrack(track) || IsSpotifyTrack(track);

    public static bool TryGetCacheTarget(
        BaseTrackInfo? track,
        out string cacheKey,
        out string sourceUrl,
        out bool isAudioOnly
    )
    {
        cacheKey = string.Empty;
        sourceUrl = string.Empty;
        isAudioOnly = false;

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
            sourceUrl = string.Concat(YouTubeVideoIdConstants.WatchBaseUrl, youtubeId);
            return true;
        }

        if (
            IsSoundCloudTrack(track)
            && TryBuildAudioOnlyTarget(
                track,
                SoundCloudIdPrefix,
                "sc-",
                out cacheKey,
                out sourceUrl
            )
        )
        {
            isAudioOnly = true;
            return true;
        }

        if (
            IsYandexMusicTrack(track)
            && TryBuildAudioOnlyTarget(
                track,
                YandexMusicIdPrefix,
                "ym-",
                out cacheKey,
                out sourceUrl
            )
        )
        {
            isAudioOnly = true;
            return true;
        }

        if (
            IsSpotifyTrack(track)
            && TryBuildAudioOnlyTarget(track, SpotifyIdPrefix, "sp-", out cacheKey, out sourceUrl)
        )
        {
            isAudioOnly = true;
            return true;
        }

        if (track.Url is not null && YouTubeVideoId.TryExtract(track.Url.ToString(), out youtubeId))
        {
            cacheKey = youtubeId;
            sourceUrl = string.Concat(YouTubeVideoIdConstants.WatchBaseUrl, youtubeId);
            return true;
        }

        return false;
    }

    public static bool MatchesCacheKey(BaseTrackInfo? track, string cacheKey)
    {
        return TryGetCacheTarget(track, out var candidate, out _, out _)
            && string.Equals(candidate, cacheKey, StringComparison.Ordinal);
    }

    private static bool HasIdPrefix(BaseTrackInfo? track, string prefix) =>
        track is not null
        && track.VideoId is not null
        && track.VideoId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    private static bool TryBuildAudioOnlyTarget(
        BaseTrackInfo track,
        string idPrefix,
        string keyPrefix,
        out string cacheKey,
        out string sourceUrl
    )
    {
        cacheKey = string.Empty;
        sourceUrl = string.Empty;

        var sourceId = track.VideoId![idPrefix.Length..].Trim();
        if (
            sourceId.Length == 0
            || !Uri.TryCreate(track.Url?.ToString(), UriKind.Absolute, out var uri)
        )
        {
            return false;
        }

        cacheKey = BuildDerivedCacheKey(keyPrefix, sourceId);
        sourceUrl = uri.AbsoluteUri;
        return true;
    }

    private static string BuildDerivedCacheKey(string keyPrefix, string sourceId)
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

        var key = string.Concat(keyPrefix, safeId);
        return key.Length <= 64 ? key : key[..64];
    }
}
