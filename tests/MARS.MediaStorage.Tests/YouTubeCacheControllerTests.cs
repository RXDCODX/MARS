using System.Net;
using System.Net.Http.Headers;
using MARS.MediaStorage.Application.YouTubeCache;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace MARS.MediaStorage.Tests;

public sealed class YouTubeCacheControllerTests : IAsyncLifetime
{
    private const string VideoId = "video-1";

    private readonly Mock<IYouTubeMediaCache> _cache = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder
            .Services.AddControllers()
            .AddApplicationPart(typeof(YouTubeCacheController).Assembly);
        builder.Services.AddSingleton(_cache.Object);

        _app = builder.Build();
        _app.MapControllers();
        await _app.StartAsync(TestContext.Current.CancellationToken);
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task ReturnsFullMediaWithCacheHeaders()
    {
        SetMedia("audio.m4a", "audio/mp4", "0123456789"u8.ToArray());

        var response = await _client.GetAsync(
            $"/api/MediaStorage/cache/{VideoId}/audio.m4a",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("audio/mp4", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            "0123456789"u8.ToArray(),
            await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)
        );
        Assert.Equal("public, max-age=86400", response.Headers.CacheControl?.ToString());
        Assert.Equal("\"video-1-audio-10\"", response.Headers.ETag?.ToString());
    }

    [Fact]
    public async Task ReturnsPartialContentForRangeRequest()
    {
        SetMedia("video.mp4", "video/mp4", "0123456789"u8.ToArray());

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/MediaStorage/cache/{VideoId}/video.mp4"
        );
        request.Headers.Range = new RangeHeaderValue(2, 5);

        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal(
            "2345"u8.ToArray(),
            await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)
        );
        Assert.Equal("bytes 2-5/10", response.Content.Headers.ContentRange?.ToString());
    }

    [Fact]
    public async Task ReturnsWebmAudioWithMatchingMimeType()
    {
        SetMedia("audio.webm", "audio/webm", "webm-bytes"u8.ToArray());

        var response = await _client.GetAsync(
            $"/api/MediaStorage/cache/{VideoId}/audio.webm",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("audio/webm", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            "webm-bytes"u8.ToArray(),
            await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task OldM4aPathDoesNotServeWebmContainer()
    {
        SetMedia("audio.webm", "audio/webm", "webm-bytes"u8.ToArray());

        var response = await _client.GetAsync(
            $"/api/MediaStorage/cache/{VideoId}/audio.m4a",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsNotFoundWhenMediaIsNotCached()
    {
        _cache
            .Setup(cache =>
                cache.OpenMediaAsync(
                    It.IsAny<string>(),
                    It.IsAny<YouTubeMediaKind>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((YouTubeCachedMedia?)null);

        var response = await _client.GetAsync(
            $"/api/MediaStorage/cache/{VideoId}/audio.m4a",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("bad.id", "audio.m4a")]
    [InlineData("video-1", "audio")]
    [InlineData("video-1", "picture.mp4")]
    [InlineData("video-1", "audio.ogg")]
    public async Task ReturnsBadRequestForInvalidRouteValues(string videoId, string fileName)
    {
        var response = await _client.GetAsync(
            $"/api/MediaStorage/cache/{videoId}/{fileName}",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private void SetMedia(string fileName, string contentType, byte[] content)
    {
        _cache
            .Setup(cache =>
                cache.OpenMediaAsync(
                    It.IsAny<string>(),
                    It.IsAny<YouTubeMediaKind>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(() =>
            {
                var buffer = new ChunkedBuffer(chunkSizeBytes: 4);
                buffer.Append(content);
                buffer.Complete();

                return Task.FromResult<YouTubeCachedMedia?>(
                    new YouTubeCachedMedia(
                        new ChunkedBufferStream(buffer),
                        content.Length,
                        contentType,
                        fileName
                    )
                );
            });
    }
}
