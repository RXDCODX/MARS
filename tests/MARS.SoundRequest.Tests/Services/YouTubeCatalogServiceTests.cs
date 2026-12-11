using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.MediaStorage;
using MARS.Platform.Infrastructure.YouTube;
using MARS.SoundRequest.Infrastructure.Services.YouTube;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Поиск YouTube и статус RAM-кеша через заменяемые API: сеть в тестах не нужна.
/// </summary>
public class YouTubeCatalogServiceTests
{
    private readonly Mock<IYouTubeApi> _youTubeApi = new();
    private readonly Mock<IMediaStorageApi> _mediaStorage = new();

    [Fact]
    public async Task SearchMapsApiResponse()
    {
        _youTubeApi
            .Setup(api => api.SearchVideosAsync("miku", 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new YouTubeVideoInfo(
                    "dQw4w9WgXcQ",
                    "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                    "Начало",
                    "Miku",
                    TimeSpan.FromSeconds(185),
                    "https://example.test/art.jpg"
                ),
            ]);

        var result = await CreateService()
            .SearchAsync("miku", 10, TestContext.Current.CancellationToken);

        var track = Assert.Single(result);
        Assert.Equal("dQw4w9WgXcQ", track.VideoId);
        Assert.Equal("Начало", track.Title);
        Assert.Equal("Miku", track.Author);
        Assert.Equal(185, track.DurationSeconds);
        Assert.Equal("https://example.test/art.jpg", track.ThumbnailUrl);
    }

    [Fact]
    public async Task EmptyQueryIsNotSentToApi()
    {
        var result = await CreateService()
            .SearchAsync("   ", 10, TestContext.Current.CancellationToken);

        Assert.Empty(result);
        _youTubeApi.Verify(
            api =>
                api.SearchVideosAsync(
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task ApiFailurePropagatesToController()
    {
        _youTubeApi
            .Setup(api =>
                api.SearchVideosAsync(
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("youtube down"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService().SearchAsync("miku", 10, TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task MissingCacheEntryIsReportedAsNone()
    {
        _mediaStorage
            .Setup(storage =>
                storage.GetYouTubeCacheStatusAsync("dQw4w9WgXcQ", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((YouTubeCacheInfo?)null);

        var result = await CreateService()
            .GetCacheStatusAsync("dQw4w9WgXcQ", TestContext.Current.CancellationToken);

        Assert.Equal("dQw4w9WgXcQ", result.VideoId);
        Assert.Equal("none", result.Status);
        Assert.Equal(string.Empty, result.MediaUrl);
    }

    [Fact]
    public async Task CacheInfoIsMapped()
    {
        _mediaStorage
            .Setup(storage =>
                storage.GetYouTubeCacheStatusAsync("dQw4w9WgXcQ", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new YouTubeCacheInfo(
                    "dQw4w9WgXcQ",
                    "ready",
                    "/api/MediaStorage/cache/dQw4w9WgXcQ/video.mp4",
                    "video",
                    "Начало",
                    185,
                    null,
                    "ready",
                    "ready",
                    null
                )
            );

        var result = await CreateService()
            .GetCacheStatusAsync("dQw4w9WgXcQ", TestContext.Current.CancellationToken);

        Assert.Equal("ready", result.Status);
        Assert.Equal("video", result.MediaKind);
        Assert.Equal("/api/MediaStorage/cache/dQw4w9WgXcQ/video.mp4", result.MediaUrl);
    }

    private YouTubeCatalogService CreateService()
    {
        var grpcClient = new Mock<IMarsGrpcClient>();
        grpcClient.SetupGet(client => client.MediaStorage).Returns(_mediaStorage.Object);

        return new YouTubeCatalogService(
            _youTubeApi.Object,
            grpcClient.Object,
            NullLogger<YouTubeCatalogService>.Instance
        );
    }
}
