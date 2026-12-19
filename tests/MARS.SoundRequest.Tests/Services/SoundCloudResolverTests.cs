using MARS.Platform.Infrastructure.YouTube;
using MARS.SoundRequest.Infrastructure.Services.SoundCloud;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.SoundRequest.Tests.Services;

public sealed class SoundCloudResolverTests
{
    private const string TrackUrl = "https://soundcloud.com/forss/flickermood";

    [Fact]
    public async Task ResolveTrackMapsYtDlpMediaAndArtwork()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var mediaApi = new Mock<IYtDlpMediaApi>();
        mediaApi
            .Setup(api => api.ResolveAsync(TrackUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new YouTubeResolvedMedia(
                    "293",
                    TrackUrl,
                    "Flickermood",
                    "Forss",
                    TimeSpan.FromSeconds(213),
                    "https://i1.sndcdn.com/artworks-000067273316-smsiqx-original.jpg",
                    false
                )
            );
        var resolver = new SoundCloudResolver(
            mediaApi.Object,
            NullLogger<SoundCloudResolver>.Instance
        );

        var track = await resolver.ResolveTrackAsync(TrackUrl, cancellationToken);

        Assert.NotNull(track);
        Assert.Equal("soundcloud:293", track!.VideoId);
        Assert.Equal(TrackUrl, track.Url.ToString());
        Assert.Equal("Flickermood", track.TrackName);
        Assert.Equal(["Forss"], track.Authors!);
        Assert.Equal(TimeSpan.FromSeconds(213), track.Duration);
        Assert.Equal(
            "https://i1.sndcdn.com/artworks-000067273316-smsiqx-original.jpg",
            track.ArtworkUrl?.ToString()
        );
    }

    [Fact]
    public async Task ResolvePlaylistSkipsEntriesWithoutUrl()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var mediaApi = new Mock<IYtDlpMediaApi>();
        mediaApi
            .Setup(api =>
                api.ResolvePlaylistAsync(
                    "https://soundcloud.com/forss/sets/test",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([
                new YouTubeResolvedMedia(
                    "1",
                    "https://soundcloud.com/forss/one",
                    "One",
                    "Forss",
                    TimeSpan.FromSeconds(60),
                    null,
                    false
                ),
                new YouTubeResolvedMedia("2", string.Empty, "Broken", null, null, null, false),
            ]);
        var resolver = new SoundCloudResolver(
            mediaApi.Object,
            NullLogger<SoundCloudResolver>.Instance
        );

        var tracks = await resolver.ResolvePlaylistAsync(
            "https://soundcloud.com/forss/sets/test",
            cancellationToken
        );

        var track = Assert.Single(tracks!);
        Assert.Equal("soundcloud:1", track.VideoId);
        Assert.Equal("One", track.TrackName);
    }
}
