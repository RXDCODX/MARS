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
/// выпало из окна, остаётся в кеше до вытеснения по LRU-лимитам.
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

    [Fact]
    public async Task FailedStateOutsideWindowIsPrunedAndRetriedOnRequeue()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await AddTracksAsync(count: 1, cancellationToken);
        var options = Options.Create(
            new YouTubeCacheOptions
            {
                WorkDirectory = Path.Combine(_workDirectory, "retry"),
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
        var api = new FakeYouTubeApi(failAudio: true, failureMessage: "audio boom")
        {
            FailVideo = true,
        };
        var worker = new YouTubeCacheWindowWorker(
            _factory,
            _repository,
            store,
            cache,
            new Application.Services.YouTubeCacheRelay(),
            api,
            new Mock<IYtDlpMediaApi>().Object,
            options,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );

        await worker.ReconcileAsync(cancellationToken);

        var failed = await cache.GetStatusAsync("vid00000000", cancellationToken);
        Assert.NotNull(failed);
        Assert.Equal("failed", failed.Status);
        Assert.Equal(1, api.AudioAttemptCount);
        Assert.Equal(1, api.VideoAttemptCount);

        // Пока трек в активном окне, состояние Failed сохраняется и не даёт
        // бесконечно повторять загрузку на каждом проходе сверки.
        await worker.ReconcileAsync(cancellationToken);
        Assert.Equal(1, api.AudioAttemptCount);
        Assert.Equal(1, api.VideoAttemptCount);
        Assert.Empty(await _repository.GetAllAsync(cancellationToken));

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await db.QueueItems.ExecuteDeleteAsync(cancellationToken);
        }

        await worker.ReconcileAsync(cancellationToken);

        // Вне окна состояние Failed очищено: ни медиа, ни RAM, ни статуса.
        Assert.Null(await cache.GetStatusAsync("vid00000000", cancellationToken));

        await AddTracksAsync(count: 1, cancellationToken);
        api.FailAudio = false;
        api.FailVideo = false;
        var queued = await cache.EnsureAsync(
            "vid00000000",
            "https://www.youtube.com/watch?v=vid00000000",
            wantVideo: true,
            cancellationToken
        );
        Assert.Equal("queued", queued.Status);

        await worker.ReconcileAsync(cancellationToken);

        Assert.Equal(2, api.AudioAttemptCount);
        Assert.Equal(2, api.VideoAttemptCount);
        Assert.Equal(1, api.AudioDownloadCount);
        Assert.Equal(1, api.VideoDownloadCount);
        Assert.Equal(
            2,
            (await _repository.GetByVideoAsync("vid00000000", cancellationToken)).Count
        );
        var ready = await cache.GetStatusAsync("vid00000000", cancellationToken);
        Assert.NotNull(ready);
        Assert.Equal("ready", ready.Status);
        Assert.Equal("video", ready.MediaKind);
    }

    [Fact]
    public async Task RamOnlyReadyStateOutsideWindowIsRestoredAfterPrune()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        _store.Write("ram-only-key", YouTubeMediaKind.Audio, CreateBuffer("ram"), "140", "m4a");
        var ensured = await _cache.EnsureAsync(
            "ram-only-key",
            "https://www.youtube.com/watch?v=ram-only-key",
            wantVideo: false,
            cancellationToken
        );
        Assert.Equal("ready", ensured.Status);

        await _worker.ReconcileAsync(cancellationToken);

        var status = await _cache.GetStatusAsync("ram-only-key", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("ready", status.Status);
        Assert.Equal("audio", status.MediaKind);
        Assert.Equal("/api/SoundRequest/cache/ram-only-key/audio.m4a", status.MediaUrl);
    }

    [Fact]
    public async Task FailureSummarySanitizesUrlsCredentialsCookiesAndTruncatesLength()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var cases = new[]
        {
            (
                Message: "bad (https://user:pass@example.com/watch?v=1&token=SECRET#frag)",
                Required: "<url>",
                Forbidden: new[] { "https://", "user:pass", "SECRET" }
            ),
            (
                Message: "url=https://example.com/path?token=SECRET2",
                Required: "url=<url>",
                Forbidden: new[] { "https://", "SECRET2" }
            ),
            (
                Message: "socks5://user:pass@proxy.example:1080 failed",
                Required: "<url>",
                Forbidden: new[] { "socks5://", "user:pass", "proxy.example" }
            ),
            (
                Message: "proxy=socks5h://user:pass@host:1080?token=SECRET3",
                Required: "<url>",
                Forbidden: new[] { "socks5h://", "user:pass", "SECRET3" }
            ),
            (
                Message: "--cookies C:\\secret\\cookies.txt failed",
                Required: "--cookies <cookies>",
                Forbidden: new[] { "secret", "cookies.txt" }
            ),
        };

        for (var index = 0; index < cases.Length; index++)
        {
            var failure = await RunFailingDownloadAsync(
                cases[index].Message,
                index,
                cancellationToken
            );

            Assert.StartsWith(
                "не удалось загрузить медиа (audio) в кэш:",
                failure.Summary,
                StringComparison.Ordinal
            );
            Assert.Contains(cases[index].Required, failure.Summary, StringComparison.Ordinal);
            foreach (var forbidden in cases[index].Forbidden)
            {
                Assert.DoesNotContain(
                    forbidden,
                    failure.Summary,
                    StringComparison.OrdinalIgnoreCase
                );
            }
        }

        var longFailure = await RunFailingDownloadAsync(
            new string('x', 2500),
            cases.Length,
            cancellationToken
        );
        Assert.True(
            longFailure.Summary.Length <= 1200,
            $"Summary слишком длинный: {longFailure.Summary.Length}"
        );
        Assert.Contains("xxxx", longFailure.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LongDownloadRefreshesProtectedWindowBeforeSaveAndStoreWrite()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        const string downloading = "vid00000000";
        const string oldProtected = "vid00000001";
        const string newProtected = "vid00000002";
        const string victim = "other000001";
        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await db.QueueItems.ExecuteDeleteAsync(cancellationToken);
            await db.Tracks.ExecuteDeleteAsync(cancellationToken);
            await db.YouTubeCacheChunks.ExecuteDeleteAsync(cancellationToken);
            await db.YouTubeCacheMedia.ExecuteDeleteAsync(cancellationToken);

            var ids = new[] { downloading, oldProtected, newProtected };
            for (var index = 0; index < ids.Length; index++)
            {
                var track = new BaseTrackInfo
                {
                    Id = Guid.NewGuid(),
                    TrackName = $"Трек {index}",
                    Url = new Uri($"https://www.youtube.com/watch?v={ids[index]}"),
                    VideoId = ids[index],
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

            var old = DateTimeOffset.Parse("2020-01-01T00:00:00Z");
            var newer = DateTimeOffset.Parse("2021-01-01T00:00:00Z");
            db.YouTubeCacheMedia.Add(
                new YouTubeCacheMedia
                {
                    VideoId = newProtected,
                    Kind = YouTubeMediaKind.Audio,
                    Container = "m4a",
                    FormatId = "140",
                    TotalBytes = 400_000,
                    UpdatedAtUtc = old,
                    LastAccessUtc = old,
                }
            );
            db.YouTubeCacheMedia.Add(
                new YouTubeCacheMedia
                {
                    VideoId = victim,
                    Kind = YouTubeMediaKind.Audio,
                    Container = "m4a",
                    FormatId = "140",
                    TotalBytes = 400_000,
                    UpdatedAtUtc = newer,
                    LastAccessUtc = newer,
                }
            );
            await db.SaveChangesAsync(cancellationToken);
        }

        var store = new YouTubeMediaCacheStore(ramMaxBytes: 8);
        store.Write(newProtected, YouTubeMediaKind.Audio, CreateBuffer("nnnn"), "140", "m4a");
        store.Write(victim, YouTubeMediaKind.Audio, CreateBuffer("vvvv"), "140", "m4a");
        var options = Options.Create(
            new YouTubeCacheOptions
            {
                WorkDirectory = Path.Combine(_workDirectory, "stale-window"),
                ChunkSizeBytes = 64 * 1024,
                RetryCount = 0,
                PersistentWindowTracks = 2,
                MemoryWindowTracks = 1,
                PublicPathPrefix = "/api/SoundRequest/cache",
                DbSizeMb = "1",
                RamSizeMb = "1024",
            }
        );
        var cache = new YouTubeMediaCacheService(
            _repository,
            store,
            options,
            new Application.Services.YouTubeCacheRelay()
        );
        var api = new FakeYouTubeApi { AudioPayloadSize = 300_000 };
        var queueChanged = false;
        api.OnAudioDownload = async () =>
        {
            queueChanged = true;
            await using var db = await _factory.CreateDbContextAsync(cancellationToken);
            await db
                .QueueItems.Where(item => item.Track!.VideoId == newProtected)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(item => item.QueueOrder, 1),
                    cancellationToken
                );
            await db
                .QueueItems.Where(item => item.Track!.VideoId == oldProtected)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(item => item.QueueOrder, 2),
                    cancellationToken
                );
        };
        var worker = new YouTubeCacheWindowWorker(
            _factory,
            _repository,
            store,
            cache,
            new Application.Services.YouTubeCacheRelay(),
            api,
            new Mock<IYtDlpMediaApi>().Object,
            options,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );

        await worker.ReconcileAsync(cancellationToken);

        Assert.True(queueChanged);
        Assert.Single(await _repository.GetByVideoAsync(newProtected, cancellationToken));
        Assert.Empty(await _repository.GetByVideoAsync(victim, cancellationToken));
        Assert.Equal(2, (await _repository.GetByVideoAsync(downloading, cancellationToken)).Count);
        Assert.True(store.Contains(newProtected, YouTubeMediaKind.Audio));
        Assert.False(store.Contains(victim, YouTubeMediaKind.Audio));
        Assert.True(store.Contains(downloading, YouTubeMediaKind.Audio));
        Assert.True(store.Contains(downloading, YouTubeMediaKind.Video));
    }

    [Fact]
    public async Task VideoDownloadRetriesNextLowerFormatWithinMaxHeightAndKeepsAudioOnFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await AddTracksAsync(count: 1, cancellationToken);

        var options = Options.Create(
            new YouTubeCacheOptions
            {
                WorkDirectory = Path.Combine(_workDirectory, "video-fallback"),
                ChunkSizeBytes = 4,
                RetryCount = 1,
                PersistentWindowTracks = 4,
                MemoryWindowTracks = 1,
                PublicPathPrefix = "/api/SoundRequest/cache",
                VideoMaxHeight = 720,
            }
        );
        var store = new YouTubeMediaCacheStore();
        var cache = new YouTubeMediaCacheService(
            _repository,
            store,
            options,
            new Application.Services.YouTubeCacheRelay()
        );
        var api = new FakeYouTubeApi
        {
            FailVideo = true,
            VideoStreams =
            [
                new YouTubeVideoStream("137", "mp4", 1920, 1080, 5_000_000),
                new YouTubeVideoStream("136", "mp4", 1280, 720, 2_500_000),
                new YouTubeVideoStream("135", "mp4", 854, 480, 1_000_000),
            ],
        };
        var worker = new YouTubeCacheWindowWorker(
            _factory,
            _repository,
            store,
            cache,
            new Application.Services.YouTubeCacheRelay(),
            api,
            new Mock<IYtDlpMediaApi>().Object,
            options,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );

        await worker.ReconcileAsync(cancellationToken);

        Assert.Equal(2, api.VideoStreamRequestCount);
        Assert.Equal(new[] { "136", "135" }, api.DownloadedVideoFormatIds);
        var rows = await _repository.GetAllAsync(cancellationToken);
        Assert.Contains(rows, row => row.Kind == YouTubeMediaKind.Audio);
        Assert.DoesNotContain(rows, row => row.Kind == YouTubeMediaKind.Video);
        var status = await cache.GetStatusAsync("vid00000000", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("failed", status.Status);
        Assert.Equal("audio", status.MediaKind);
        Assert.Equal("ready", status.AudioStatus);
        Assert.Equal("failed", status.VideoStatus);
    }

    [Fact]
    public async Task VideoDownloadSecondAttemptCachesLowerFormat()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await AddTracksAsync(count: 1, cancellationToken);

        var options = Options.Create(
            new YouTubeCacheOptions
            {
                WorkDirectory = Path.Combine(_workDirectory, "video-fallback-success"),
                ChunkSizeBytes = 4,
                RetryCount = 1,
                PersistentWindowTracks = 4,
                MemoryWindowTracks = 1,
                PublicPathPrefix = "/api/SoundRequest/cache",
                VideoMaxHeight = 1080,
            }
        );
        var store = new YouTubeMediaCacheStore();
        var cache = new YouTubeMediaCacheService(
            _repository,
            store,
            options,
            new Application.Services.YouTubeCacheRelay()
        );
        var api = new FakeYouTubeApi
        {
            FailVideoAttempts = 1,
            VideoStreams =
            [
                new YouTubeVideoStream("137", "mp4", 1920, 1080, 5_000_000),
                new YouTubeVideoStream("136", "mp4", 1280, 720, 2_500_000),
            ],
        };
        var worker = new YouTubeCacheWindowWorker(
            _factory,
            _repository,
            store,
            cache,
            new Application.Services.YouTubeCacheRelay(),
            api,
            new Mock<IYtDlpMediaApi>().Object,
            options,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );

        await worker.ReconcileAsync(cancellationToken);

        Assert.Equal(2, api.VideoStreamRequestCount);
        Assert.Equal(new[] { "137", "136" }, api.DownloadedVideoFormatIds);
        var video = Assert.Single(
            await _repository.GetByVideoAsync("vid00000000", cancellationToken),
            row => row.Kind == YouTubeMediaKind.Video
        );
        Assert.Equal("136", video.FormatId);
        Assert.Equal("mp4", video.Container);
        var status = await cache.GetStatusAsync("vid00000000", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("ready", status.Status);
        Assert.Equal("video", status.MediaKind);
    }

    private async Task<BusinessActivity> RunFailingDownloadAsync(
        string failureMessage,
        int index,
        CancellationToken cancellationToken
    )
    {
        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await db.QueueItems.ExecuteDeleteAsync(cancellationToken);
            await db.Tracks.ExecuteDeleteAsync(cancellationToken);
            await db.YouTubeCacheChunks.ExecuteDeleteAsync(cancellationToken);
            await db.YouTubeCacheMedia.ExecuteDeleteAsync(cancellationToken);
        }

        await AddTracksAsync(count: 1, cancellationToken);
        var activities = new List<BusinessActivity>();
        var activity = new Mock<IBusinessActivityLogger>();
        activity
            .Setup(logger => logger.Log(It.IsAny<BusinessActivity>()))
            .Callback<BusinessActivity>(activities.Add);
        var options = Options.Create(
            new YouTubeCacheOptions
            {
                WorkDirectory = Path.Combine(_workDirectory, $"sanitize-{index}"),
                ChunkSizeBytes = 4,
                RetryCount = 0,
                PersistentWindowTracks = 4,
                MemoryWindowTracks = 1,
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
            new FakeYouTubeApi(failAudio: true, failureMessage: failureMessage),
            new Mock<IYtDlpMediaApi>().Object,
            options,
            activity.Object,
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );

        await worker.ReconcileAsync(cancellationToken);

        return Assert.Single(activities, item => item.Action == "prefetch-failed");
    }

    private static ChunkedBuffer CreateBuffer(string content)
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 4);
        buffer.Append(Encoding.ASCII.GetBytes(content));
        buffer.Complete();
        return buffer;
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

    private sealed class FakeYouTubeApi(
        bool failAudio = false,
        string failureMessage = "audio download failed"
    ) : IYouTubeApi
    {
        public bool FailAudio { get; set; } = failAudio;

        public bool FailVideo { get; set; }

        public int FailVideoAttempts { get; set; }

        public string FailureMessage { get; set; } = failureMessage;

        public int AudioPayloadSize { get; set; }

        public IReadOnlyList<YouTubeVideoStream>? VideoStreams { get; set; }

        public Func<Task>? OnAudioDownload { get; set; }

        public Func<Task>? OnVideoDownload { get; set; }

        public int AudioAttemptCount { get; private set; }

        public int VideoAttemptCount { get; private set; }

        public int VideoStreamRequestCount { get; private set; }

        public int AudioDownloadCount { get; private set; }

        public int VideoDownloadCount { get; private set; }

        public List<string> DownloadedVideoFormatIds { get; } = [];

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
        )
        {
            VideoStreamRequestCount++;
            return Task.FromResult<IReadOnlyList<YouTubeVideoStream>>(
                VideoStreams ?? [new YouTubeVideoStream("609", "mp4", 640, 360, 500000, true)]
            );
        }

        public async Task DownloadAsync(
            string videoId,
            YouTubeAudioStream stream,
            string filePath,
            CancellationToken cancellationToken = default
        )
        {
            AudioAttemptCount++;
            if (FailAudio)
            {
                throw new InvalidOperationException(FailureMessage);
            }

            AudioDownloadCount++;
            var content =
                AudioPayloadSize > 0
                    ? new byte[AudioPayloadSize]
                    : Encoding.UTF8.GetBytes($"audio-{videoId}");
            await File.WriteAllBytesAsync(filePath, content, cancellationToken);
            if (OnAudioDownload is not null)
            {
                await OnAudioDownload();
            }
        }

        public async Task<string?> DownloadVideoAsync(
            string videoId,
            YouTubeVideoStream stream,
            string filePath,
            CancellationToken cancellationToken = default
        )
        {
            VideoAttemptCount++;
            DownloadedVideoFormatIds.Add(stream.FormatId);
            if (FailVideo || VideoAttemptCount <= FailVideoAttempts)
            {
                throw new InvalidOperationException(FailureMessage);
            }

            VideoDownloadCount++;
            await File.WriteAllBytesAsync(
                filePath,
                Encoding.UTF8.GetBytes($"video-{videoId}"),
                cancellationToken
            );
            if (OnVideoDownload is not null)
            {
                await OnVideoDownload();
            }

            return "mp4";
        }
    }
}
