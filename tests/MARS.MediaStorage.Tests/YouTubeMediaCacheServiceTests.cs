using MARS.MediaStorage.Application.YouTubeCache;
using MARS.MediaStorage.Domain.Entities;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Сверка статуса в БД с реальным содержимым RAM-кеша: LRU-вытеснение живёт
/// только в памяти, и без сверки клиент видел бы <c>ready</c>, а <c>/cache</c>
/// отвечал бы 404.
/// </summary>
public sealed class YouTubeMediaCacheServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task MemoryEvictionIsReportedAsEvictedAndRequeued()
    {
        var entry = ReadyAudioEntry();
        var repository = new InMemoryRepository(entry);
        var store = CreateStore(budgetBytes: 10);
        var prefetcher = new RecordingPrefetcher();
        var activities = new Mock<IBusinessActivityLogger>();
        var service = CreateService(repository, store, prefetcher, activities.Object);
        var cancellationToken = TestContext.Current.CancellationToken;

        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("aaaaaa"), "140", "m4a");
        store.Write("video-2", YouTubeMediaKind.Audio, CreateBuffer("bbbbbb"), "18", "m4a");

        Assert.False(store.Contains("video-1", YouTubeMediaKind.Audio));

        var status = await service.GetStatusAsync("video-1", cancellationToken);

        Assert.NotNull(status);
        Assert.Equal("evicted", status.Status);
        Assert.Equal(string.Empty, status.MediaUrl);
        Assert.Equal(YouTubeMediaCacheStatus.Evicted, entry.AudioStatus);

        var ensured = await service.EnsureAsync(
            "video-1",
            "https://youtu.be/video-1",
            wantVideo: false,
            cancellationToken
        );

        Assert.Equal("queued", ensured.Status);
        var request = Assert.Single(prefetcher.Requests);
        Assert.Equal("video-1", request.VideoId);
        Assert.True(request.WantAudio);
        Assert.False(request.WantVideo);
        Assert.Equal(YouTubeMediaCacheStatus.Queued, entry.AudioStatus);
        activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "youtube-cache"
                        && entry.Action == "prefetch-requested"
                        && entry.SubjectId == "video-1"
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task ReadyFileStillInMemoryKeepsReadyStatus()
    {
        var entry = ReadyAudioEntry();
        var repository = new InMemoryRepository(entry);
        var store = CreateStore(budgetBytes: 1024);
        var service = CreateService(repository, store, new RecordingPrefetcher());

        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("aaaaaa"), "140", "m4a");

        var status = await service.GetStatusAsync("video-1", TestContext.Current.CancellationToken);

        Assert.NotNull(status);
        Assert.Equal("ready", status.Status);
        Assert.EndsWith("/video-1/audio.m4a", status.MediaUrl);
    }

    /// <summary>
    /// Открытие кэша отдаёт настоящий контейнер и поток: клиент получает
    /// Content-Type и имя файла, совпадающие с байтами, а не заглушку mp4.
    /// </summary>
    [Fact]
    public async Task OpenMediaAsyncReturnsCachedStreamWithRealContainer()
    {
        var repository = new InMemoryRepository(ReadyAudioEntry());
        var store = CreateStore(budgetBytes: 1024);
        var service = CreateService(repository, store, new RecordingPrefetcher());
        var cancellationToken = TestContext.Current.CancellationToken;

        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("aaaaaa"), "140", "m4a");

        var media = await service.OpenMediaAsync(
            "video-1",
            YouTubeMediaKind.Audio,
            cancellationToken
        );

        Assert.NotNull(media);
        Assert.Equal("audio/mp4", media.ContentType);
        Assert.Equal("audio.m4a", media.FileName);
        Assert.Equal(6, media.Length);

        media.Stream.Dispose();
    }

    [Fact]
    public async Task OpenMediaAsyncReturnsNullWhenNothingIsCached()
    {
        var service = CreateService(
            new InMemoryRepository(),
            CreateStore(budgetBytes: 1024),
            new RecordingPrefetcher()
        );

        var media = await service.OpenMediaAsync(
            "video-1",
            YouTubeMediaKind.Audio,
            TestContext.Current.CancellationToken
        );

        Assert.Null(media);
    }

    /// <summary>
    /// После рестарта процесса память пуста, а статусы Ready в БД лгут: сброс
    /// помечает записи Evicted и чистит RAM, чтобы прогрев пошёл заново.
    /// </summary>
    [Fact]
    public async Task ResetOnStartupMarksEntriesEvictedAndClearsStore()
    {
        var repository = new InMemoryRepository(ReadyAudioEntry());
        var store = CreateStore(budgetBytes: 1024);
        var service = CreateService(repository, store, new RecordingPrefetcher());

        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("aaaaaa"), "140", "m4a");

        await service.ResetOnStartupAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, repository.ResetCalls);
        Assert.False(store.Contains("video-1", YouTubeMediaKind.Audio));
        Assert.Equal(0, store.TotalBytes);
    }

    private static YouTubeMediaCacheEntry ReadyAudioEntry() =>
        new()
        {
            VideoId = "video-1",
            Url = "https://youtu.be/video-1",
            Title = "Ролик",
            AudioStatus = YouTubeMediaCacheStatus.Ready,
            VideoStatus = YouTubeMediaCacheStatus.None,
            AudioFormatId = "140",
            AudioContainer = "m4a",
            AudioBytes = 6,
            CreatedAtUtc = Now,
            LastAccessUtc = Now,
            UpdatedAtUtc = Now,
        };

    private static YouTubeMediaCacheService CreateService(
        IYouTubeMediaCacheRepository repository,
        YouTubeMediaCacheStore store,
        IYouTubeMediaCachePrefetcher prefetcher,
        IBusinessActivityLogger? activity = null
    ) =>
        new(
            repository,
            store,
            prefetcher,
            Options.Create(
                new YouTubeCacheOptions { PublicPathPrefix = "/api/MediaStorage/cache" }
            ),
            new FakeTimeProvider(Now),
            activity ?? Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeMediaCacheService>.Instance
        );

    private static YouTubeMediaCacheStore CreateStore(long budgetBytes) =>
        new(
            Options.Create(
                new YouTubeCacheOptions
                {
                    BudgetBytes = budgetBytes,
                    ChunkSizeBytes = 4,
                    PinWindowMinutes = 0,
                }
            ),
            new FakeTimeProvider(Now),
            NullLogger<YouTubeMediaCacheStore>.Instance
        );

    private static ChunkedBuffer CreateBuffer(string content)
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 4);
        buffer.Append(System.Text.Encoding.ASCII.GetBytes(content));
        buffer.Complete();
        return buffer;
    }

    private sealed class RecordingPrefetcher : IYouTubeMediaCachePrefetcher
    {
        public List<YouTubeCachePrefetchRequest> Requests { get; } = [];

        public void Enqueue(YouTubeCachePrefetchRequest request) => Requests.Add(request);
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
        )
        {
            ResetCalls++;
            return Task.FromResult(0);
        }

        public int ResetCalls { get; private set; }
    }
}
