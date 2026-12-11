using Grpc.Core;
using MARS.MediaStorage.Api.Rest.Grpc;
using MARS.MediaStorage.Application.Alerts;
using MARS.MediaStorage.Application.Downloads;
using MARS.MediaStorage.Application.RandomMemes;
using MARS.MediaStorage.Application.YouTubeCache;
using MARS.Shared.Contracts.MediaStorage;
using Moq;
using Moq.Protected;

namespace MARS.MediaStorage.Tests;

public sealed class MediaStorageGrpcServiceYouTubeCacheTests
{
    private readonly Mock<IAlertService> _alerts = new();
    private readonly Mock<IRandomMemePlaybackService> _playback = new();
    private readonly Mock<IMediaDownloadJobService> _downloadJobs = new();
    private readonly Mock<IYouTubeMediaCache> _cache = new();
    private readonly Mock<ServerCallContext> _context = new();

    public MediaStorageGrpcServiceYouTubeCacheTests()
    {
        _context
            .Protected()
            .SetupGet<CancellationToken>("CancellationTokenCore")
            .Returns(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task EnsureMapsCacheInfoToResponse()
    {
        _cache
            .Setup(cache =>
                cache.EnsureAsync(
                    "video-1",
                    "https://youtu.be/video-1",
                    true,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new YouTubeCacheInfo(
                    "video-1",
                    "ready",
                    "/api/MediaStorage/cache/video-1/video.mp4",
                    "video",
                    "Тестовый ролик",
                    120.5,
                    "https://img.test/art.jpg",
                    "ready",
                    "ready",
                    null
                )
            );

        var response = await Service()
            .EnsureYouTubeCache(
                new EnsureYouTubeCacheRequest
                {
                    VideoId = "video-1",
                    Url = "https://youtu.be/video-1",
                    WantVideo = true,
                },
                _context.Object
            );

        Assert.Equal("video-1", response.VideoId);
        Assert.Equal("ready", response.Status);
        Assert.Equal("video", response.MediaKind);
        Assert.Equal("/api/MediaStorage/cache/video-1/video.mp4", response.MediaUrl);
        Assert.Equal("Тестовый ролик", response.Title);
        Assert.Equal(120.5, response.DurationSeconds);
        Assert.Equal("https://img.test/art.jpg", response.ArtworkUrl);
        Assert.Equal("ready", response.AudioStatus);
        Assert.Equal("ready", response.VideoStatus);
        Assert.Equal(string.Empty, response.FailureReason);
    }

    [Fact]
    public async Task GetStatusReturnsNotFoundWhenCacheEntryIsMissing()
    {
        _cache
            .Setup(cache => cache.GetStatusAsync("video-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync((YouTubeCacheInfo?)null);

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            Service()
                .GetYouTubeCacheStatus(
                    new YouTubeCacheStatusRequest { VideoId = "video-1" },
                    _context.Object
                )
        );

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
    }

    [Theory]
    [InlineData("bad.id", "https://youtu.be/x")]
    [InlineData("video-1", "")]
    public async Task EnsureRejectsInvalidArguments(string videoId, string url)
    {
        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            Service()
                .EnsureYouTubeCache(
                    new EnsureYouTubeCacheRequest { VideoId = videoId, Url = url },
                    _context.Object
                )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }

    private MediaStorageGrpcService Service() =>
        new(_alerts.Object, _playback.Object, _downloadJobs.Object, _cache.Object);
}
