using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

namespace MARS.SoundRequest.Tests.Services;

public sealed class MediaCacheIdentityTests
{
    [Fact]
    public void YouTubeTrackUsesVideoIdAndCanonicalUrl()
    {
        var track = new BaseTrackInfo
        {
            TrackName = "Track",
            Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
            VideoId = "dQw4w9WgXcQ",
        };

        var found = MediaCacheIdentity.TryGetCacheTarget(
            track,
            out var cacheKey,
            out var sourceUrl,
            out var isAudioOnly
        );

        Assert.True(found);
        Assert.Equal("dQw4w9WgXcQ", cacheKey);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", sourceUrl);
        Assert.False(isAudioOnly);
    }

    [Fact]
    public void SoundCloudTrackUsesDerivedSafeKeyAndOriginalUrl()
    {
        var track = new BaseTrackInfo
        {
            TrackName = "Flickermood",
            Url = new Uri("https://soundcloud.com/forss/flickermood"),
            VideoId = "soundcloud:293",
        };

        var found = MediaCacheIdentity.TryGetCacheTarget(
            track,
            out var cacheKey,
            out var sourceUrl,
            out var isAudioOnly
        );

        Assert.True(found);
        Assert.Equal("sc-293", cacheKey);
        Assert.Equal("https://soundcloud.com/forss/flickermood", sourceUrl);
        Assert.True(isAudioOnly);
        Assert.True(MediaCacheIdentity.MatchesCacheKey(track, "sc-293"));
        Assert.False(MediaCacheIdentity.MatchesCacheKey(track, "other"));
    }

    [Fact]
    public void YandexMusicTrackUsesYmKeyAndAudioOnlyFlag()
    {
        const string trackUrl = "https://music.yandex.ru/album/39688866/track/143540328";
        var track = new BaseTrackInfo
        {
            TrackName = "VIBE COP",
            Url = new Uri(trackUrl),
            VideoId = "yandexmusic:143540328",
        };

        var found = MediaCacheIdentity.TryGetCacheTarget(
            track,
            out var cacheKey,
            out var sourceUrl,
            out var isAudioOnly
        );

        Assert.True(found);
        Assert.Equal("ym-143540328", cacheKey);
        Assert.Equal(trackUrl, sourceUrl);
        Assert.True(isAudioOnly);
        Assert.True(MediaCacheIdentity.IsYandexMusicTrack(track));
        Assert.False(MediaCacheIdentity.IsSoundCloudTrack(track));
        Assert.True(MediaCacheIdentity.IsAudioOnlyTrack(track));
        Assert.True(MediaCacheIdentity.MatchesCacheKey(track, "ym-143540328"));
        Assert.False(MediaCacheIdentity.MatchesCacheKey(track, "sc-143540328"));
    }

    [Fact]
    public void SpotifyTrackUsesSpKeyAndCachesVideoFromYouTube()
    {
        const string youtubeUrl = "https://www.youtube.com/watch?v=MV_3Dpw-BRY";
        var track = new BaseTrackInfo
        {
            TrackName = "Never Gonna Give You Up",
            Url = new Uri(youtubeUrl),
            VideoId = "spotify:4uLU6hMCjMI75M1A2tKUQC",
        };

        var found = MediaCacheIdentity.TryGetCacheTarget(
            track,
            out var cacheKey,
            out var sourceUrl,
            out var isAudioOnly
        );

        Assert.True(found);
        Assert.Equal("sp-4uLU6hMCjMI75M1A2tKUQC", cacheKey);
        Assert.Equal(youtubeUrl, sourceUrl);
        Assert.False(isAudioOnly);
        Assert.True(MediaCacheIdentity.IsSpotifyTrack(track));
        Assert.False(MediaCacheIdentity.IsSoundCloudTrack(track));
        Assert.False(MediaCacheIdentity.IsAudioOnlyTrack(track));
        Assert.True(MediaCacheIdentity.MatchesCacheKey(track, "sp-4uLU6hMCjMI75M1A2tKUQC"));
        Assert.False(MediaCacheIdentity.MatchesCacheKey(track, "MV_3Dpw-BRY"));
    }

    [Fact]
    public void YandexMusicUnsafeAndLongIdIsSanitized()
    {
        var unsafeTrack = new BaseTrackInfo
        {
            TrackName = "Unsafe",
            Url = new Uri("https://music.yandex.ru/album/1/track/2"),
            VideoId = "yandexmusic:абв",
        };
        var longTrack = new BaseTrackInfo
        {
            TrackName = "Long",
            Url = new Uri("https://music.yandex.ru/album/1/track/3"),
            VideoId = "yandexmusic:" + new string('a', 100),
        };

        Assert.True(
            MediaCacheIdentity.TryGetCacheTarget(
                unsafeTrack,
                out var unsafeKey,
                out _,
                out var unsafeAudioOnly
            )
        );
        Assert.True(unsafeAudioOnly);
        Assert.StartsWith("ym-", unsafeKey);
        Assert.True(unsafeKey.Length > 3);
        Assert.True(
            MediaCacheIdentity.TryGetCacheTarget(
                longTrack,
                out var longKey,
                out _,
                out var longAudioOnly
            )
        );
        Assert.True(longAudioOnly);
        Assert.StartsWith("ym-", longKey);
        Assert.Equal(64, longKey.Length);
    }
}
