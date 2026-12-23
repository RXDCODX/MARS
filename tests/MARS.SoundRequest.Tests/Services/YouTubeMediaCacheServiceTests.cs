using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
using Microsoft.Extensions.Options;

namespace MARS.SoundRequest.Tests.Services;

public sealed class YouTubeMediaCacheServiceTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();
    private readonly YouTubeCacheRepository _repository;
    private readonly YouTubeMediaCacheStore _store = new();
    private readonly YouTubeMediaCacheService _service;

    public YouTubeMediaCacheServiceTests()
    {
        _repository = new YouTubeCacheRepository(_factory);
        _service = new YouTubeMediaCacheService(
            _repository,
            _store,
            new MutableOptionsMonitor<YouTubeCacheOptions>(
                new YouTubeCacheOptions
                {
                    ChunkSizeBytes = 4,
                    PublicPathPrefix = "/api/SoundRequest/cache",
                }
            ),
            new Application.Services.YouTubeCacheRelay()
        );
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task EnsureStatusAndOpenMediaUsePersistentChunks()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        Assert.Null(await _service.GetStatusAsync("vid00000000", cancellationToken));

        var queued = await _service.EnsureAsync(
            "vid00000000",
            "https://www.youtube.com/watch?v=vid00000000",
            wantVideo: true,
            cancellationToken
        );
        Assert.Equal("queued", queued.Status);
        Assert.Equal("queued", queued.AudioStatus);
        Assert.Equal("queued", queued.VideoStatus);
        Assert.Equal(string.Empty, queued.MediaUrl);

        var tempFile = Path.GetTempFileName();
        await File.WriteAllBytesAsync(tempFile, "audio"u8.ToArray(), cancellationToken);
        try
        {
            await _repository.SaveAsync(
                "vid00000000",
                YouTubeMediaKind.Audio,
                "m4a",
                "140",
                tempFile,
                4,
                cancellationToken
            );
        }
        finally
        {
            File.Delete(tempFile);
        }

        var ready = await _service.EnsureAsync(
            "vid00000000",
            "https://www.youtube.com/watch?v=vid00000000",
            wantVideo: false,
            cancellationToken
        );
        Assert.Equal("ready", ready.AudioStatus);
        Assert.Equal("audio", ready.MediaKind);
        Assert.Equal("/api/SoundRequest/cache/vid00000000/audio.m4a", ready.MediaUrl);

        var opened = await _service.OpenMediaAsync(
            "vid00000000",
            YouTubeMediaKind.Audio,
            cancellationToken
        );
        Assert.NotNull(opened);
        using var reader = new StreamReader(opened.Stream);
        Assert.Equal("audio", await reader.ReadToEndAsync(cancellationToken));
        Assert.Equal("audio/mp4", opened.ContentType);
        Assert.Equal("audio.m4a", opened.FileName);

        Assert.Null(
            await _service.OpenMediaAsync("missing00000", YouTubeMediaKind.Video, cancellationToken)
        );
    }
}
