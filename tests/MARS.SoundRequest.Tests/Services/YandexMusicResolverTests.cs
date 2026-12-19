using MARS.Platform.Infrastructure.YouTube;
using MARS.SoundRequest.Infrastructure.Services.YandexMusic;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.SoundRequest.Tests.Services;

public sealed class YandexMusicResolverTests
{
    private const string TrackUrl = "https://music.yandex.ru/album/39688866/track/143540328";

    [Fact]
    public async Task ResolveTrackMapsYtDlpMediaAndArtwork()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var mediaApi = new Mock<IYtDlpMediaApi>();
        mediaApi
            .Setup(api => api.ResolveAsync(TrackUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new YouTubeResolvedMedia(
                    "143540328",
                    TrackUrl,
                    "VIBE COP",
                    "HEALTH",
                    TimeSpan.FromSeconds(173),
                    "https://music-avatars.music.yandex.net/album/39688866/400x400",
                    false
                )
            );
        var resolver = new YandexMusicResolver(
            mediaApi.Object,
            NullLogger<YandexMusicResolver>.Instance
        );

        var track = await resolver.ResolveTrackAsync(TrackUrl, cancellationToken);

        Assert.NotNull(track);
        Assert.Equal("yandexmusic:143540328", track!.VideoId);
        Assert.Equal(TrackUrl, track.Url.ToString());
        Assert.Equal("VIBE COP", track.TrackName);
        Assert.Equal(["HEALTH"], track.Authors!);
        Assert.Equal(TimeSpan.FromSeconds(173), track.Duration);
        Assert.Equal(
            "https://music-avatars.music.yandex.net/album/39688866/400x400",
            track.ArtworkUrl?.ToString()
        );
    }

    [Fact]
    public async Task ResolveTrackUsesFallbackTitleAndHandlesApiFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var mediaApi = new Mock<IYtDlpMediaApi>();
        mediaApi
            .SetupSequence(api => api.ResolveAsync(TrackUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new YouTubeResolvedMedia(
                    "143540328",
                    TrackUrl,
                    string.Empty,
                    null,
                    null,
                    null,
                    false
                )
            )
            .ThrowsAsync(new InvalidOperationException("smart_preview"));
        var resolver = new YandexMusicResolver(
            mediaApi.Object,
            NullLogger<YandexMusicResolver>.Instance
        );

        var track = await resolver.ResolveTrackAsync(TrackUrl, cancellationToken);
        var failed = await resolver.ResolveTrackAsync(TrackUrl, cancellationToken);

        Assert.NotNull(track);
        Assert.Equal("Unknown Yandex Music Track", track!.TrackName);
        Assert.Null(track.Authors);
        Assert.Equal(TimeSpan.Zero, track.Duration);
        Assert.Null(track.ArtworkUrl);
        Assert.Null(failed);
    }

    [Fact]
    public async Task ResolvePlaylistSkipsEntriesWithoutUrl()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        const string playlistUrl = "https://music.yandex.ru/album/39688866";
        var mediaApi = new Mock<IYtDlpMediaApi>();
        mediaApi
            .Setup(api => api.ResolvePlaylistAsync(playlistUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new YouTubeResolvedMedia(
                    "1",
                    "https://music.yandex.ru/album/39688866/track/1",
                    "One",
                    "Artist",
                    TimeSpan.FromSeconds(60),
                    null,
                    false
                ),
                new YouTubeResolvedMedia("2", string.Empty, "Broken", null, null, null, false),
            ]);
        var resolver = new YandexMusicResolver(
            mediaApi.Object,
            NullLogger<YandexMusicResolver>.Instance
        );

        var tracks = await resolver.ResolvePlaylistAsync(playlistUrl, cancellationToken);

        var track = Assert.Single(tracks!);
        Assert.Equal("yandexmusic:1", track.VideoId);
        Assert.Equal("One", track.TrackName);
    }
}
