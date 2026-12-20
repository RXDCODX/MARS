using System.Text;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;
using MARS.SoundRequest.Tests.Grpc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Окно фонового кеша: текущий + 3 в БД, текущий + следующий в RAM; всё, что
/// выпало из очереди, удаляется из обеих областей.
/// </summary>
public sealed class YouTubeCacheWindowWorkerTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();
    private readonly string _workDirectory = Path.Combine(
        Path.GetTempPath(),
        $"mars-yt-tests-{Guid.NewGuid():N}"
    );
    private readonly YouTubeCacheRepository _repository;
    private readonly YouTubeMediaCacheStore _store = new();
    private readonly YouTubeMediaCacheService _cache;
    private readonly YouTubeCacheWindowWorker _worker;

    public YouTubeCacheWindowWorkerTests()
    {
        _repository = new YouTubeCacheRepository(_factory);
        var options = Options.Create(
            new YouTubeCacheOptions
            {
                WorkDirectory = _workDirectory,
                ChunkSizeBytes = 4,
                RetryCount = 0,
                PersistentWindowTracks = 4,
                MemoryWindowTracks = 2,
                PublicPathPrefix = "/api/SoundRequest/cache",
                VideoMaxHeight = 1080,
            }
        );
        _cache = new YouTubeMediaCacheService(
            _repository,
            _store,
            options,
            new Application.Services.YouTubeCacheRelay()
        );
        _worker = new YouTubeCacheWindowWorker(
            _factory,
            _repository,
            _store,
            _cache,
            new Application.Services.YouTubeCacheRelay(),
            new FakeYouTubeApi(),
            new Mock<IYtDlpMediaApi>().Object,
            options,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );
    }

    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_workDirectory))
        {
            Directory.Delete(_workDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task CachesFourInDatabaseAndTwoInMemoryAndKeepsTracksOutsideWindow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await AddQueueAsync(cancellationToken);

        await _worker.ReconcileAsync(cancellationToken);

        var all = await _repository.GetAllAsync(cancellationToken);
        var storedIds = all.Select(item => item.VideoId).Distinct().OrderBy(id => id).ToArray();
        Assert.Equal(
            new[] { "vid00000000", "vid00000001", "vid00000002", "vid00000003" },
            storedIds
        );
        Assert.All(
            storedIds,
            videoId =>
            {
                Assert.Contains(
                    all,
                    item => item.VideoId == videoId && item.Kind == YouTubeMediaKind.Audio
                );
                Assert.Contains(
                    all,
                    item => item.VideoId == videoId && item.Kind == YouTubeMediaKind.Video
                );
            }
        );

        Assert.True(_store.Contains("vid00000000", YouTubeMediaKind.Audio));
        Assert.True(_store.Contains("vid00000000", YouTubeMediaKind.Video));
        Assert.True(_store.Contains("vid00000001", YouTubeMediaKind.Video));
        Assert.False(_store.Contains("vid00000002", YouTubeMediaKind.Audio));
        Assert.False(_store.Contains("vid00000003", YouTubeMediaKind.Video));

        var buffer = await _repository.ReadBufferAsync(
            "vid00000000",
            YouTubeMediaKind.Video,
            4,
            cancellationToken
        );
        Assert.NotNull(buffer);
        Assert.Equal(_store.TryOpen("vid00000000", YouTubeMediaKind.Video)!.Length, buffer.Length);

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await db
                .QueueItems.Where(item => item.Track!.VideoId == "vid00000000")
                .ExecuteDeleteAsync(cancellationToken);
        }

        await _worker.ReconcileAsync(cancellationToken);

        all = await _repository.GetAllAsync(cancellationToken);
        storedIds = all.Select(item => item.VideoId).Distinct().OrderBy(id => id).ToArray();
        Assert.Equal(
            new[] { "vid00000000", "vid00000001", "vid00000002", "vid00000003", "vid00000004" },
            storedIds
        );
        // Ушедший из окна трек остаётся в кеше, пока не заполнит лимит.
        Assert.True(_store.Contains("vid00000000", YouTubeMediaKind.Audio));
        Assert.True(_store.Contains("vid00000001", YouTubeMediaKind.Video));
        Assert.True(_store.Contains("vid00000002", YouTubeMediaKind.Video));
        Assert.False(_store.Contains("vid00000003", YouTubeMediaKind.Audio));
        Assert.False(_store.Contains("vid00000004", YouTubeMediaKind.Audio));

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await db.QueueItems.ExecuteDeleteAsync(cancellationToken);
        }

        await _worker.ReconcileAsync(cancellationToken);

        Assert.Equal(5, (await _repository.GetAllAsync(cancellationToken)).Count / 2);
        Assert.True(_store.Contains("vid00000000", YouTubeMediaKind.Audio));
        var status = await _cache.GetStatusAsync("vid00000000", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("ready", status.Status);
    }

    [Fact]
    public async Task BackgroundWorkerDrainsQueueWindowAndStops()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await AddTracksAsync(count: 1, cancellationToken);

        await ((IHostedService)_worker).StartAsync(cancellationToken);
        try
        {
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                var rows = await _repository.GetAllAsync(cancellationToken);
                if (rows.Count == 2)
                {
                    break;
                }

                await Task.Delay(50, cancellationToken);
            }
        }
        finally
        {
            await ((IHostedService)_worker).StopAsync(cancellationToken);
        }

        var all = await _repository.GetAllAsync(cancellationToken);
        Assert.Equal(2, all.Count);
        Assert.True(_store.Contains("vid00000000", YouTubeMediaKind.Audio));
    }

    [Fact]
    public async Task FailedAudioRetriesThenVideoStillCachesAndStatusIsFailed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await AddTracksAsync(count: 1, cancellationToken);

        var options = Options.Create(
            new YouTubeCacheOptions
            {
                WorkDirectory = Path.Combine(_workDirectory, "failing"),
                ChunkSizeBytes = 4,
                RetryCount = 1,
                PersistentWindowTracks = 4,
                MemoryWindowTracks = 2,
            }
        );
        var store = new YouTubeMediaCacheStore();
        var cache = new YouTubeMediaCacheService(
            _repository,
            store,
            options,
            new Application.Services.YouTubeCacheRelay()
        );
        var activity = new Mock<IBusinessActivityLogger>();
        var worker = new YouTubeCacheWindowWorker(
            _factory,
            _repository,
            store,
            cache,
            new Application.Services.YouTubeCacheRelay(),
            new FakeYouTubeApi(failAudio: true),
            new Mock<IYtDlpMediaApi>().Object,
            options,
            activity.Object,
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );

        await worker.ReconcileAsync(cancellationToken);

        var rows = await _repository.GetAllAsync(cancellationToken);
        Assert.DoesNotContain(rows, row => row.Kind == YouTubeMediaKind.Audio);
        Assert.Contains(rows, row => row.Kind == YouTubeMediaKind.Video);
        var status = await cache.GetStatusAsync("vid00000000", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("failed", status.Status);
        Assert.Equal("video", status.MediaKind);

        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(item =>
                        item.Action == "prefetch-failed"
                        && item.Summary.Contains("audio download failed", StringComparison.Ordinal)
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task SoundCloudTrackCachesOnlyAudioWithDerivedKey()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await db.QueueItems.ExecuteDeleteAsync(cancellationToken);
            await db.Tracks.ExecuteDeleteAsync(cancellationToken);
            var track = new BaseTrackInfo
            {
                Id = Guid.NewGuid(),
                TrackName = "Flickermood",
                Url = new Uri("https://soundcloud.com/forss/flickermood"),
                VideoId = "soundcloud:293",
                Duration = TimeSpan.FromSeconds(213),
            };
            db.Tracks.Add(track);
            db.QueueItems.Add(
                new QueueItem
                {
                    Id = Guid.NewGuid(),
                    TrackId = track.Id,
                    Track = track,
                    QueueOrder = 0,
                    RequestedByTwitchId = "viewer",
                }
            );
            await db.SaveChangesAsync(cancellationToken);
        }

        var mediaApi = new Mock<IYtDlpMediaApi>();
        mediaApi
            .Setup(api =>
                api.DownloadAudioAsync(
                    "https://soundcloud.com/forss/flickermood",
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (string url, string path, CancellationToken cancellationToken) =>
                {
                    File.WriteAllBytes(path, Encoding.UTF8.GetBytes("soundcloud-audio"));
                    return new YouTubeDownloadedAudio("m4a", "hls_aac_160k");
                }
            );
        var options = Options.Create(
            new YouTubeCacheOptions
            {
                WorkDirectory = Path.Combine(_workDirectory, "soundcloud"),
                ChunkSizeBytes = 4,
                RetryCount = 0,
                PersistentWindowTracks = 4,
                MemoryWindowTracks = 2,
                PublicPathPrefix = "/api/SoundRequest/cache",
            }
        );
        var store = new YouTubeMediaCacheStore();
        var cache = new YouTubeMediaCacheService(
            _repository,
            store,
            options,
            new Application.Services.YouTubeCacheRelay()
        );
        var worker = new YouTubeCacheWindowWorker(
            _factory,
            _repository,
            store,
            cache,
            new Application.Services.YouTubeCacheRelay(),
            new FakeYouTubeApi(),
            mediaApi.Object,
            options,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );

        await worker.ReconcileAsync(cancellationToken);

        var row = Assert.Single(await _repository.GetAllAsync(cancellationToken));
        Assert.Equal("sc-293", row.VideoId);
        Assert.Equal(YouTubeMediaKind.Audio, row.Kind);
        Assert.Equal("m4a", row.Container);
        Assert.Equal("hls_aac_160k", row.FormatId);
        Assert.Equal("audio/mp4", YouTubeCachePaths.ContentType(row.Kind, row.Container));

        var status = await cache.GetStatusAsync("sc-293", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("ready", status!.Status);
        Assert.Equal("audio", status.MediaKind);
        Assert.Equal("/api/SoundRequest/cache/sc-293/audio.m4a", status.MediaUrl);
    }

    [Fact]
    public async Task YandexMusicTrackCachesOnlyAudioWithDerivedKeyAndMp3Container()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        const string trackUrl = "https://music.yandex.ru/album/39688866/track/143540328";
        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await db.QueueItems.ExecuteDeleteAsync(cancellationToken);
            await db.Tracks.ExecuteDeleteAsync(cancellationToken);
            var track = new BaseTrackInfo
            {
                Id = Guid.NewGuid(),
                TrackName = "VIBE COP",
                Url = new Uri(trackUrl),
                VideoId = "yandexmusic:143540328",
                Duration = TimeSpan.FromSeconds(173),
            };
            db.Tracks.Add(track);
            db.QueueItems.Add(
                new QueueItem
                {
                    Id = Guid.NewGuid(),
                    TrackId = track.Id,
                    Track = track,
                    QueueOrder = 0,
                    RequestedByTwitchId = "viewer",
                }
            );
            await db.SaveChangesAsync(cancellationToken);
        }

        var mediaApi = new Mock<IYtDlpMediaApi>();
        mediaApi
            .Setup(api =>
                api.DownloadAudioAsync(trackUrl, It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                (string url, string path, CancellationToken cancellation) =>
                {
                    File.WriteAllBytes(path, Encoding.UTF8.GetBytes("yandex-audio"));
                    return new YouTubeDownloadedAudio("mp3", "mp3_320");
                }
            );
        var activity = new Mock<IBusinessActivityLogger>();
        var options = Options.Create(
            new YouTubeCacheOptions
            {
                WorkDirectory = Path.Combine(_workDirectory, "yandex"),
                ChunkSizeBytes = 4,
                RetryCount = 0,
                PersistentWindowTracks = 4,
                MemoryWindowTracks = 2,
                PublicPathPrefix = "/api/SoundRequest/cache",
            }
        );
        var store = new YouTubeMediaCacheStore();
        var cache = new YouTubeMediaCacheService(
            _repository,
            store,
            options,
            new Application.Services.YouTubeCacheRelay()
        );
        var worker = new YouTubeCacheWindowWorker(
            _factory,
            _repository,
            store,
            cache,
            new Application.Services.YouTubeCacheRelay(),
            new FakeYouTubeApi(),
            mediaApi.Object,
            options,
            activity.Object,
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );

        await worker.ReconcileAsync(cancellationToken);

        var row = Assert.Single(await _repository.GetAllAsync(cancellationToken));
        Assert.Equal("ym-143540328", row.VideoId);
        Assert.Equal(YouTubeMediaKind.Audio, row.Kind);
        Assert.Equal("mp3", row.Container);
        Assert.Equal("mp3_320", row.FormatId);
        Assert.Equal("audio/mpeg", YouTubeCachePaths.ContentType(row.Kind, row.Container));

        var status = await cache.GetStatusAsync("ym-143540328", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("ready", status!.Status);
        Assert.Equal("audio", status.MediaKind);
        Assert.Equal("/api/SoundRequest/cache/ym-143540328/audio.mp3", status.MediaUrl);

        mediaApi.Verify(
            api =>
                api.DownloadAudioAsync(trackUrl, It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(item =>
                        item.Action == "prefetched"
                        && item.Platform == "YandexMusic"
                        && item.SubjectType == "yandex-music-track"
                    )
                ),
            Times.Once
        );
    }

    private Task AddQueueAsync(CancellationToken cancellationToken) =>
        AddTracksAsync(count: 5, cancellationToken);

    private async Task AddTracksAsync(int count, CancellationToken cancellationToken)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        await db.QueueItems.ExecuteDeleteAsync(cancellationToken);
        await db.Tracks.ExecuteDeleteAsync(cancellationToken);
        for (var index = 0; index < count; index++)
        {
            var videoId = $"vid{index:D8}";
            var track = new BaseTrackInfo
            {
                Id = Guid.NewGuid(),
                TrackName = $"Трек {index}",
                Url = new Uri($"https://www.youtube.com/watch?v={videoId}"),
                VideoId = videoId,
                Duration = TimeSpan.FromMinutes(3),
            };
            db.Tracks.Add(track);
            db.QueueItems.Add(
                new QueueItem
                {
                    Id = Guid.NewGuid(),
                    TrackId = track.Id,
                    Track = track,
                    QueueOrder = index,
                    RequestedByTwitchId = "viewer",
                }
            );
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private sealed class FakeYouTubeApi(bool failAudio = false) : IYouTubeApi
    {
        public Task<IReadOnlyList<YouTubePlaylistInfo>> SearchPlaylistsAsync(
            string query,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<YouTubeVideoInfo>> SearchVideosAsync(
            string query,
            int maxResults,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<YouTubeVideoInfo>> GetPlaylistVideosAsync(
            string playlistUrl,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<YouTubeVideoInfo?> GetVideoAsync(
            string videoUrlOrId,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<YouTubeAudioStream>> GetAudioStreamsAsync(
            string videoId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<YouTubeAudioStream>>([
                new YouTubeAudioStream("140", "m4a", 128000, true),
            ]);

        public Task<IReadOnlyList<YouTubeVideoStream>> GetVideoStreamsAsync(
            string videoId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<YouTubeVideoStream>>([
                new YouTubeVideoStream("609", "mp4", 640, 360, 500000, true),
            ]);

        public Task DownloadAsync(
            string videoId,
            YouTubeAudioStream stream,
            string filePath,
            CancellationToken cancellationToken = default
        )
        {
            if (failAudio)
            {
                throw new InvalidOperationException("audio download failed");
            }

            File.WriteAllBytes(filePath, Encoding.UTF8.GetBytes($"audio-{videoId}"));
            return Task.CompletedTask;
        }

        public Task<string?> DownloadVideoAsync(
            string videoId,
            YouTubeVideoStream stream,
            string filePath,
            CancellationToken cancellationToken = default
        )
        {
            File.WriteAllBytes(filePath, Encoding.UTF8.GetBytes($"video-{videoId}"));
            return Task.FromResult<string?>("mp4");
        }
    }
}
