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
            out var isSoundCloud
        );

        Assert.True(found);
        Assert.Equal("dQw4w9WgXcQ", cacheKey);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", sourceUrl);
        Assert.False(isSoundCloud);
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
            out var isSoundCloud
        );

        Assert.True(found);
        Assert.Equal("sc-293", cacheKey);
        Assert.Equal("https://soundcloud.com/forss/flickermood", sourceUrl);
        Assert.True(isSoundCloud);
        Assert.True(MediaCacheIdentity.MatchesCacheKey(track, "sc-293"));
        Assert.False(MediaCacheIdentity.MatchesCacheKey(track, "other"));
    }
}
