using MARS.MediaStorage.Application.YouTubeCache;
using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Infrastructure.Media.YouTube;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Wolverine;

namespace MARS.MediaStorage.Tests;

public sealed class YouTubeMediaCachePrefetchServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DownloadsAudioBeforeVideoAndPublishesBothEvents()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        var repository = new InMemoryRepository(entry);
        var calls = new List<string>();
        var api = CreateApi(
            onAudio: path =>
            {
                calls.Add("audio");
                File.WriteAllBytes(path, "audio-bytes"u8.ToArray());
            },
            onVideo: path =>
            {
                calls.Add("video");
                File.WriteAllBytes(path, "video-bytes"u8.ToArray());
            }
        );
        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var bus = CreateBus(events);
        var store = CreateStore(workDirectory);
        var activities = new Mock<IBusinessActivityLogger>();
        var service = CreateService(
            api,
            repository,
            store,
            bus,
            workDirectory,
            activity: activities.Object
        );

        try
        {
            await service.ProcessAsync(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", true, true),
                TestContext.Current.CancellationToken
            );
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }

        Assert.Equal(new[] { "audio", "video" }, calls);
        Assert.Equal(YouTubeMediaCacheStatus.Ready, entry.AudioStatus);
        Assert.Equal(YouTubeMediaCacheStatus.Ready, entry.VideoStatus);
        Assert.Equal("audio-bytes"u8.Length, entry.AudioBytes);
        Assert.Equal("video-bytes"u8.Length, entry.VideoBytes);
        Assert.Equal("audio-format", entry.AudioFormatId);
        Assert.Equal("video-format", entry.VideoFormatId);
        Assert.Equal("Тестовый ролик", entry.Title);

        Assert.NotNull(store.TryOpen("video-1", YouTubeMediaKind.Audio));
        Assert.NotNull(store.TryOpen("video-1", YouTubeMediaKind.Video));

        Assert.Equal(2, events.Count);
        Assert.All(events, item => Assert.True(item.Succeeded));
        Assert.Equal(new[] { "audio", "video" }, events.Select(item => item.Kind));
        Assert.EndsWith("/video-1/audio.m4a", events[0].MediaUrl);
        Assert.EndsWith("/video-1/video.mp4", events[1].MediaUrl);
        activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "youtube-cache"
                        && entry.Action == "prefetched"
                        && entry.SubjectId == "video-1"
                    )
                ),
            Times.Exactly(2)
        );
    }

    /// <summary>
    /// Очередь разбирает фоновый воркер, а не прямой вызов шага: проверяется
    /// связка Enqueue → ExecuteAsync → RunWorkerAsync и штатная остановка.
    /// Ждём наблюдаемое состояние, а не фиксированную паузу.
    /// </summary>
    [Fact]
    public async Task EnqueuedRequestIsDrainedByBackgroundWorkerAndStopsCleanly()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        var repository = new InMemoryRepository(entry);
        var api = CreateApi(onAudio: path => File.WriteAllBytes(path, "audio"u8.ToArray()));
        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var service = CreateService(
            api,
            repository,
            CreateStore(workDirectory),
            CreateBus(events),
            workDirectory
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        try
        {
            service.Enqueue(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", true, false)
            );

            await service.StartAsync(cancellationToken);
            await WaitUntilAsync(() => entry.AudioStatus == YouTubeMediaCacheStatus.Ready);
            await service.StopAsync(cancellationToken);
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }

        Assert.Equal(YouTubeMediaCacheStatus.Ready, entry.AudioStatus);
        var completed = Assert.Single(events);
        Assert.True(completed.Succeeded);
        Assert.Equal("audio", completed.Kind);
    }

    [Fact]
    public void EnqueueRejectsNullRequest()
    {
        var workDirectory = CreateWorkDirectory();
        var service = CreateService(
            CreateApi(),
            new InMemoryRepository(),
            CreateStore(workDirectory),
            CreateBus([]),
            workDirectory
        );

        try
        {
            Assert.Throws<ArgumentNullException>(() => service.Enqueue(null!));
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }
    }

    [Fact]
    public async Task PrefersM4aOverHigherBitrateWebm()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        entry.VideoStatus = YouTubeMediaCacheStatus.None;
        var repository = new InMemoryRepository(entry);
        var api = CreateApi(
            onAudio: path => File.WriteAllBytes(path, "audio"u8.ToArray()),
            audioStreams:
            [
                new YouTubeAudioStream("webm-high", "webm", 256_000, true),
                new YouTubeAudioStream("m4a-best", "m4a", 128_000, true),
            ]
        );
        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var service = CreateService(
            api,
            repository,
            CreateStore(workDirectory),
            CreateBus(events),
            workDirectory
        );

        try
        {
            await service.ProcessAsync(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", true, false),
                TestContext.Current.CancellationToken
            );
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }

        api.Verify(
            client =>
                client.DownloadAsync(
                    It.IsAny<string>(),
                    It.Is<YouTubeAudioStream>(stream => stream.FormatId == "m4a-best"),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        Assert.Equal("m4a", entry.AudioContainer);
        Assert.EndsWith("/video-1/audio.m4a", Assert.Single(events).MediaUrl);
    }

    [Fact]
    public async Task FallsBackToWebmWithMatchingContentTypeAndUrl()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        entry.VideoStatus = YouTubeMediaCacheStatus.None;
        var repository = new InMemoryRepository(entry);
        var api = CreateApi(
            onAudio: path => File.WriteAllBytes(path, "webm-audio"u8.ToArray()),
            audioStreams: [new YouTubeAudioStream("opus-stream", "webm", 160_000, true)]
        );
        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var store = CreateStore(workDirectory);
        var service = CreateService(api, repository, store, CreateBus(events), workDirectory);

        try
        {
            await service.ProcessAsync(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", true, false),
                TestContext.Current.CancellationToken
            );

            var cached = store.TryOpen("video-1", YouTubeMediaKind.Audio);
            Assert.NotNull(cached);
            Assert.Equal("webm", cached.Container);
            Assert.Equal(
                "audio/webm",
                YouTubeCachePaths.ContentType(YouTubeMediaKind.Audio, cached.Container)
            );
            Assert.Equal(
                "audio.webm",
                YouTubeCachePaths.FileName(YouTubeMediaKind.Audio, cached.Container)
            );

            var info = await CreateCacheService(repository, store)
                .GetStatusAsync("video-1", TestContext.Current.CancellationToken);
            Assert.NotNull(info);
            Assert.EndsWith("/video-1/audio.webm", info.MediaUrl);
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }

        Assert.Equal("webm", entry.AudioContainer);
        Assert.EndsWith("/video-1/audio.webm", Assert.Single(events).MediaUrl);
    }

    [Fact]
    public async Task RetriesDownloadAndSucceedsOnNextAttempt()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        entry.VideoStatus = YouTubeMediaCacheStatus.None;
        var repository = new InMemoryRepository(entry);
        var attempts = 0;
        var api = CreateApi(onAudio: path =>
        {
            attempts++;
            if (attempts == 1)
            {
                throw new InvalidOperationException("временный сбой");
            }

            File.WriteAllBytes(path, "ok"u8.ToArray());
        });
        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var service = CreateService(
            api,
            repository,
            CreateStore(workDirectory),
            CreateBus(events),
            workDirectory,
            retryCount: 1
        );

        try
        {
            await service.ProcessAsync(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", true, false),
                TestContext.Current.CancellationToken
            );
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }

        Assert.Equal(2, attempts);
        Assert.Equal(YouTubeMediaCacheStatus.Ready, entry.AudioStatus);
        Assert.Equal(2, entry.AttemptCount);
        Assert.Single(events);
        Assert.True(events[0].Succeeded);
    }

    [Fact]
    public async Task FailedDownloadMarksStatusAndSanitizesUrlInReason()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        entry.VideoStatus = YouTubeMediaCacheStatus.None;
        var repository = new InMemoryRepository(entry);
        var api = CreateApi(onAudio: _ =>
            throw new InvalidOperationException(
                "не удалось скачать https://example.test/secret?token=abc"
            )
        );
        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var activities = new Mock<IBusinessActivityLogger>();
        var service = CreateService(
            api,
            repository,
            CreateStore(workDirectory),
            CreateBus(events),
            workDirectory,
            retryCount: 0,
            activity: activities.Object
        );

        try
        {
            await service.ProcessAsync(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", true, false),
                TestContext.Current.CancellationToken
            );
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }

        Assert.Equal(YouTubeMediaCacheStatus.Failed, entry.AudioStatus);
        Assert.NotNull(entry.FailureReason);
        Assert.DoesNotContain("secret", entry.FailureReason);
        Assert.Contains("<url>", entry.FailureReason);

        var completed = Assert.Single(events);
        Assert.False(completed.Succeeded);
        Assert.Equal("failed", completed.Status);
        Assert.Null(completed.MediaUrl);
        Assert.NotNull(completed.FailureReason);
        Assert.DoesNotContain("token", completed.FailureReason);
        activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "youtube-cache"
                        && entry.Action == "prefetch-failed"
                        && entry.Outcome == BusinessActivityOutcome.Failed
                    ),
                    It.IsAny<InvalidOperationException>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DoesNotDownloadVideoWhenOnlyAudioRequested()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        entry.VideoStatus = YouTubeMediaCacheStatus.None;
        var repository = new InMemoryRepository(entry);
        var api = CreateApi(onAudio: path => File.WriteAllBytes(path, "a"u8.ToArray()));
        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var service = CreateService(
            api,
            repository,
            CreateStore(workDirectory),
            CreateBus(events),
            workDirectory
        );

        try
        {
            await service.ProcessAsync(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", true, false),
                TestContext.Current.CancellationToken
            );
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }

        Assert.Equal(YouTubeMediaCacheStatus.Ready, entry.AudioStatus);
        Assert.Equal(YouTubeMediaCacheStatus.None, entry.VideoStatus);
        api.Verify(
            client =>
                client.DownloadVideoAsync(
                    It.IsAny<string>(),
                    It.IsAny<YouTubeVideoStream>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        Assert.Single(events);
    }

    [Fact]
    public async Task PrefersHighestHeightAndMergesAudioForVideoOnly()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        entry.VideoStatus = YouTubeMediaCacheStatus.None;
        entry.AudioStatus = YouTubeMediaCacheStatus.None;
        var repository = new InMemoryRepository(entry);
        var api = CreateApi(
            onVideo: path => File.WriteAllBytes(path, "video-only-bytes"u8.ToArray()),
            videoStreams:
            [
                new YouTubeVideoStream("video-only-1080", "mp4", 1920, 1080, 4_000_000),
                new YouTubeVideoStream("muxed-720", "mp4", 1280, 720, 2_000_000, HasAudio: true),
            ]
        );
        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var store = CreateStore(workDirectory);
        var service = CreateService(api, repository, store, CreateBus(events), workDirectory);

        try
        {
            await service.ProcessAsync(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", false, true),
                TestContext.Current.CancellationToken
            );

            // 1080p video-only не отбрасывается ради 720p muxed: звук
            // докачивается через withAudio, качество не теряется.
            api.Verify(
                client =>
                    client.DownloadVideoAsync(
                        It.IsAny<string>(),
                        It.Is<YouTubeVideoStream>(stream =>
                            stream.FormatId == "video-only-1080" && !stream.HasAudio
                        ),
                        It.IsAny<string>(),
                        It.IsAny<CancellationToken>()
                    ),
                Times.Once
            );

            Assert.Equal(
                "video.mp4",
                YouTubeCachePaths.FileName(YouTubeMediaKind.Video, entry.VideoContainer)
            );
            Assert.EndsWith("/video-1/video.mp4", Assert.Single(events).MediaUrl);
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }
    }

    [Fact]
    public async Task VideoContainerComesFromDownloadedFileNotHardcodedMp4()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        entry.VideoStatus = YouTubeMediaCacheStatus.None;
        entry.AudioStatus = YouTubeMediaCacheStatus.None;
        var repository = new InMemoryRepository(entry);
        var api = CreateApi(
            onVideo: path => File.WriteAllBytes(path, "mkv-bytes"u8.ToArray()),
            videoStreams: [new YouTubeVideoStream("video-format", "webm", 1920, 1080, 3_000_000)]
        );
        api.Setup(client =>
                client.DownloadVideoAsync(
                    It.IsAny<string>(),
                    It.IsAny<YouTubeVideoStream>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<string, YouTubeVideoStream, string, CancellationToken>(
                (_, _, path, _) => File.WriteAllBytes(path, "mkv-bytes"u8.ToArray())
            )
            .ReturnsAsync("mkv");

        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var store = CreateStore(workDirectory);
        var service = CreateService(api, repository, store, CreateBus(events), workDirectory);

        try
        {
            await service.ProcessAsync(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", false, true),
                TestContext.Current.CancellationToken
            );

            var cached = store.TryOpen("video-1", YouTubeMediaKind.Video);
            Assert.NotNull(cached);
            Assert.Equal("mkv", cached.Container);
            Assert.Equal(
                "video/x-matroska",
                YouTubeCachePaths.ContentType(YouTubeMediaKind.Video, cached.Container)
            );

            var completed = Assert.Single(events);
            Assert.EndsWith("/video-1/video.mkv", completed.MediaUrl);
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }
    }

    [Fact]
    public async Task PublishesFromSingletonWithValidatedScopes()
    {
        var workDirectory = CreateWorkDirectory();
        var entry = CreateEntry();
        entry.VideoStatus = YouTubeMediaCacheStatus.None;
        var repository = new InMemoryRepository(entry);
        var api = CreateApi(onAudio: path => File.WriteAllBytes(path, "audio"u8.ToArray()));
        var events = new List<YouTubeMediaCacheCompletedEvent>();
        var bus = CreateBus(events);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(api.Object);
        services.AddSingleton<IYouTubeMediaCacheRepository>(repository);
        services.AddSingleton(CreateStore(workDirectory));
        services.AddSingleton<IOptions<YouTubeCacheOptions>>(
            Options.Create(
                new YouTubeCacheOptions
                {
                    ChunkSizeBytes = 4,
                    PinWindowMinutes = 10,
                    PublicPathPrefix = "/api/MediaStorage/cache",
                    WorkDirectory = workDirectory,
                    VideoMaxHeight = 1080,
                }
            )
        );
        services.AddSingleton(Mock.Of<IBusinessActivityLogger>());
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        services.AddScoped(_ => bus.Object);
        services.AddSingleton<YouTubeMediaCachePrefetchService>();

        await using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }
        );

        try
        {
            var service = provider.GetRequiredService<YouTubeMediaCachePrefetchService>();

            await service.ProcessAsync(
                new YouTubeCachePrefetchRequest("video-1", "https://youtu.be/video-1", true, false),
                TestContext.Current.CancellationToken
            );
        }
        finally
        {
            DeleteDirectory(workDirectory);
        }

        Assert.Single(events);
        Assert.True(events[0].Succeeded);
    }

    private static Mock<IYouTubeApi> CreateApi(
        Action<string>? onAudio = null,
        Action<string>? onVideo = null,
        IReadOnlyList<YouTubeAudioStream>? audioStreams = null,
        IReadOnlyList<YouTubeVideoStream>? videoStreams = null
    )
    {
        var api = new Mock<IYouTubeApi>();

        api.Setup(client => client.GetVideoAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new YouTubeVideoInfo(
                    "video-1",
                    "https://youtu.be/video-1",
                    "Тестовый ролик",
                    "Автор",
                    TimeSpan.FromSeconds(120),
                    "https://img.test/art.jpg"
                )
            );

        api.Setup(client =>
                client.GetAudioStreamsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                audioStreams
                    ??
                    [
                        new YouTubeAudioStream("audio-format", "m4a", 128_000, true),
                        new YouTubeAudioStream("audio-low", "m4a", 64_000, true),
                    ]
            );

        api.Setup(client =>
                client.GetVideoStreamsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                videoStreams
                    ??
                    [
                        new YouTubeVideoStream("video-format", "mp4", 1920, 1080, 3_000_000),
                        new YouTubeVideoStream("video-720", "mp4", 1280, 720, 1_500_000),
                    ]
            );

        api.Setup(client =>
                client.DownloadAsync(
                    It.IsAny<string>(),
                    It.IsAny<YouTubeAudioStream>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<string, YouTubeAudioStream, string, CancellationToken>(
                (_, _, path, _) => onAudio?.Invoke(path)
            )
            .Returns(Task.CompletedTask);

        api.Setup(client =>
                client.DownloadVideoAsync(
                    It.IsAny<string>(),
                    It.IsAny<YouTubeVideoStream>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<string, YouTubeVideoStream, string, CancellationToken>(
                (_, _, path, _) => onVideo?.Invoke(path)
            )
            .ReturnsAsync("mp4");

        return api;
    }

    private static Mock<IMessageBus> CreateBus(List<YouTubeMediaCacheCompletedEvent> events)
    {
        var bus = new Mock<IMessageBus>();

        bus.Setup(messageBus =>
                messageBus.PublishAsync(
                    It.IsAny<YouTubeMediaCacheCompletedEvent>(),
                    It.IsAny<DeliveryOptions>()
                )
            )
            .Callback<YouTubeMediaCacheCompletedEvent, DeliveryOptions?>(
                (message, _) => events.Add(message)
            );

        return bus;
    }

    private static YouTubeMediaCachePrefetchService CreateService(
        Mock<IYouTubeApi> api,
        InMemoryRepository repository,
        YouTubeMediaCacheStore store,
        Mock<IMessageBus> bus,
        string workDirectory,
        IBusinessActivityLogger? activity = null,
        int retryCount = 0
    )
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => bus.Object);

        var provider = services.BuildServiceProvider();

        return new YouTubeMediaCachePrefetchService(
            api.Object,
            repository,
            store,
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(
                new YouTubeCacheOptions
                {
                    ChunkSizeBytes = 4,
                    RetryCount = retryCount,
                    PinWindowMinutes = 10,
                    PublicPathPrefix = "/api/MediaStorage/cache",
                    WorkDirectory = workDirectory,
                    VideoMaxHeight = 1080,
                }
            ),
            new FakeTimeProvider(Now),
            activity ?? Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeMediaCachePrefetchService>.Instance
        );
    }

    private static YouTubeMediaCacheStore CreateStore(string workDirectory)
    {
        _ = workDirectory;

        return new YouTubeMediaCacheStore(
            Options.Create(
                new YouTubeCacheOptions
                {
                    BudgetBytes = 1024 * 1024,
                    ChunkSizeBytes = 4,
                    PinWindowMinutes = 10,
                }
            ),
            new FakeTimeProvider(Now),
            NullLogger<YouTubeMediaCacheStore>.Instance
        );
    }

    private static YouTubeMediaCacheService CreateCacheService(
        InMemoryRepository repository,
        YouTubeMediaCacheStore store
    ) =>
        new(
            repository,
            store,
            new NoopPrefetcher(),
            Options.Create(
                new YouTubeCacheOptions { PublicPathPrefix = "/api/MediaStorage/cache" }
            ),
            new FakeTimeProvider(Now),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeMediaCacheService>.Instance
        );

    private static YouTubeMediaCacheEntry CreateEntry() =>
        new()
        {
            VideoId = "video-1",
            Url = "https://youtu.be/video-1",
            Title = "https://youtu.be/video-1",
            AudioStatus = YouTubeMediaCacheStatus.Queued,
            VideoStatus = YouTubeMediaCacheStatus.Queued,
            LastAccessUtc = Now,
            CreatedAtUtc = Now,
            UpdatedAtUtc = Now,
        };

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Фоновый прогрев YouTube не завершился.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    private static string CreateWorkDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "mars-ytcache-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException) { }
    }

    private sealed class NoopPrefetcher : IYouTubeMediaCachePrefetcher
    {
        public void Enqueue(YouTubeCachePrefetchRequest request) { }
    }

    private sealed class InMemoryRepository(params YouTubeMediaCacheEntry[] entries)
        : IYouTubeMediaCacheRepository
    {
        private readonly Dictionary<string, YouTubeMediaCacheEntry> _entries = entries.ToDictionary(
            entry => entry.VideoId,
            StringComparer.Ordinal
        );

        public Task<YouTubeMediaCacheEntry?> GetAsync(
            string videoId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(_entries.GetValueOrDefault(videoId));

        public Task AddAsync(
            YouTubeMediaCacheEntry entry,
            CancellationToken cancellationToken = default
        )
        {
            _entries[entry.VideoId] = entry;
            return Task.CompletedTask;
        }

        public Task UpdateAsync(
            YouTubeMediaCacheEntry entry,
            CancellationToken cancellationToken = default
        )
        {
            _entries[entry.VideoId] = entry;
            return Task.CompletedTask;
        }

        public Task<int> ResetToEvictedAsync(
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(0);
    }
}
