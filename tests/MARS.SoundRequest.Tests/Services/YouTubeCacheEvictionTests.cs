using System.Text;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Tests.Services;

public sealed class YouTubeCacheEvictionTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();
    private readonly string _workDirectory = Path.Combine(
        Path.GetTempPath(),
        $"mars-yt-layer-{Guid.NewGuid():N}"
    );
    private readonly YouTubeCacheRepository _repository;

    public YouTubeCacheEvictionTests()
    {
        _repository = new YouTubeCacheRepository(_factory);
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
    public async Task DbEvictionKeepsRamCopyUntilRamEvictedAndStatusPointsToAvailableKind()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var stack = CreateStack(store: new YouTubeMediaCacheStore(ramMaxBytes: 8));
        await SaveFileAsync(
            "track-a",
            YouTubeMediaKind.Audio,
            "aaaa"u8.ToArray(),
            cancellationToken
        );
        await SaveFileAsync(
            "track-a",
            YouTubeMediaKind.Video,
            "vvvv"u8.ToArray(),
            cancellationToken
        );

        var initial = await stack.Cache.GetStatusAsync("track-a", cancellationToken);
        Assert.NotNull(initial);
        Assert.Equal("ready", initial.Status);
        Assert.Equal("video", initial.MediaKind);

        stack.Store.Write("track-a", YouTubeMediaKind.Audio, CreateBuffer("aaaa"), "140", "m4a");
        var removed = new List<string>();
        var completions = new List<YouTubeCacheCompletion>();
        stack.Relay.Removed += videoId =>
        {
            removed.Add(videoId);
            return Task.CompletedTask;
        };
        stack.Relay.Completed += completion =>
        {
            completions.Add(completion);
            return Task.CompletedTask;
        };

        var evicted = await SaveFileWithLimitAsync(
            "track-b",
            YouTubeMediaKind.Audio,
            "bbbb"u8.ToArray(),
            dbMaxBytes: 8,
            protectedVideoIds: new HashSet<string>(StringComparer.Ordinal),
            cancellationToken
        );
        Assert.Equal(["track-a"], evicted);

        await stack.Cache.HandleEvictedAsync(evicted, cancellationToken);

        Assert.Empty(removed);
        var opened = await stack.Cache.OpenMediaAsync(
            "track-a",
            YouTubeMediaKind.Audio,
            cancellationToken
        );
        Assert.NotNull(opened);
        Assert.Equal("aaaa", await ReadAllAsync(opened, cancellationToken));

        var partial = await stack.Cache.GetStatusAsync("track-a", cancellationToken);
        Assert.NotNull(partial);
        Assert.Equal("ready", partial.Status);
        Assert.Equal("audio", partial.MediaKind);
        Assert.Equal("/api/SoundRequest/cache/track-a/audio.m4a", partial.MediaUrl);
        Assert.Equal("ready", partial.AudioStatus);
        Assert.Equal("evicted", partial.VideoStatus);
        Assert.Contains(
            completions,
            completion =>
                completion.VideoId == "track-a"
                && completion.Kind == YouTubeMediaKind.Audio
                && completion.ReplacesReadyMedia
        );

        stack.Store.Write("track-b", YouTubeMediaKind.Audio, CreateBuffer("bbbb"), "140", "m4a");
        var evictedFromRam = stack.Store.Write(
            "track-c",
            YouTubeMediaKind.Audio,
            CreateBuffer("cccc"),
            "140",
            "m4a"
        );
        Assert.Equal(["track-a"], evictedFromRam);

        await stack.Cache.HandleEvictedAsync(evictedFromRam, cancellationToken);

        Assert.Contains("track-a", removed);
        Assert.Null(await stack.Cache.GetStatusAsync("track-a", cancellationToken));
    }

    [Fact]
    public async Task RamEvictionKeepsDatabaseTrackReadyWithoutRemoval()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var stack = CreateStack(store: new YouTubeMediaCacheStore(ramMaxBytes: 8));
        await SaveFileAsync(
            "track-a",
            YouTubeMediaKind.Audio,
            "aaaa"u8.ToArray(),
            cancellationToken
        );
        await SaveFileAsync(
            "track-a",
            YouTubeMediaKind.Video,
            "vvvv"u8.ToArray(),
            cancellationToken
        );
        var initial = await stack.Cache.GetStatusAsync("track-a", cancellationToken);
        Assert.NotNull(initial);
        Assert.Equal("ready", initial.Status);

        var removed = new List<string>();
        stack.Relay.Removed += videoId =>
        {
            removed.Add(videoId);
            return Task.CompletedTask;
        };

        stack.Store.Write("track-a", YouTubeMediaKind.Audio, CreateBuffer("aaaa"), "140", "m4a");
        stack.Store.Write("track-a", YouTubeMediaKind.Video, CreateBuffer("vvvv"), "609", "mp4");
        var evicted = stack.Store.Write(
            "track-b",
            YouTubeMediaKind.Audio,
            CreateBuffer("bbbb"),
            "140",
            "m4a"
        );
        Assert.Equal(["track-a"], evicted);

        await stack.Cache.HandleEvictedAsync(evicted, cancellationToken);

        Assert.Empty(removed);
        var after = await stack.Cache.GetStatusAsync("track-a", cancellationToken);
        Assert.NotNull(after);
        Assert.Equal("ready", after.Status);
        Assert.Equal("video", after.MediaKind);
        Assert.Equal("/api/SoundRequest/cache/track-a/video.mp4", after.MediaUrl);

        var opened = await stack.Cache.OpenMediaAsync(
            "track-a",
            YouTubeMediaKind.Video,
            cancellationToken
        );
        Assert.NotNull(opened);
        Assert.Equal("vvvv", await ReadAllAsync(opened, cancellationToken));
    }

    [Fact]
    public async Task WorkerDoesNotRedownloadKindAlreadyInRamWithoutDbRow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await AddQueueAsync(cancellationToken, "vid00000000");
        var stack = CreateStack();
        stack.Store.Write(
            "vid00000000",
            YouTubeMediaKind.Audio,
            CreateBuffer("ram-audio"),
            "140",
            "m4a"
        );

        await stack.Worker.ReconcileAsync(cancellationToken);

        Assert.Empty(stack.Api.AudioDownloads);
        Assert.Equal(["vid00000000"], stack.Api.VideoDownloads);
        var rows = await _repository.GetAllAsync(cancellationToken);
        var row = Assert.Single(rows);
        Assert.Equal(YouTubeMediaKind.Video, row.Kind);
        Assert.Equal("vid00000000", row.VideoId);

        var status = await stack.Cache.GetStatusAsync("vid00000000", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("ready", status.Status);
        Assert.Equal("video", status.MediaKind);
        Assert.Equal("/api/SoundRequest/cache/vid00000000/video.mp4", status.MediaUrl);
        Assert.True(stack.Store.Contains("vid00000000", YouTubeMediaKind.Audio));
    }

    [Fact]
    public async Task WorkerTrimsDatabaseOverLimitKeepingProtectedWindow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await AddQueueAsync(cancellationToken, "vid00000000");
        await SaveFileAsync(
            "vid00000000",
            YouTubeMediaKind.Audio,
            "aaaa"u8.ToArray(),
            cancellationToken
        );
        await SaveFileAsync(
            "vid00000000",
            YouTubeMediaKind.Video,
            "vvvv"u8.ToArray(),
            cancellationToken
        );
        var old = DateTimeOffset.Parse("2000-01-01T00:00:00Z");
        await SetLastAccessAsync("vid00000000", YouTubeMediaKind.Audio, old, cancellationToken);
        await SetLastAccessAsync("vid00000000", YouTubeMediaKind.Video, old, cancellationToken);
        await InsertMetadataAsync(
            "old-outside",
            YouTubeMediaKind.Audio,
            600_000,
            DateTimeOffset.Parse("2020-01-01T00:00:00Z"),
            cancellationToken
        );
        await InsertMetadataAsync(
            "new-outside",
            YouTubeMediaKind.Audio,
            600_000,
            DateTimeOffset.Parse("2021-01-01T00:00:00Z"),
            cancellationToken
        );
        var stack = CreateStack(CreateOptions(dbSizeMb: "1"));
        var removed = new List<string>();
        stack.Relay.Removed += videoId =>
        {
            removed.Add(videoId);
            return Task.CompletedTask;
        };

        await stack.Worker.ReconcileAsync(cancellationToken);

        Assert.Contains("old-outside", removed);
        Assert.DoesNotContain("vid00000000", removed);
        Assert.DoesNotContain("new-outside", removed);
        Assert.Empty(await _repository.GetByVideoAsync("old-outside", cancellationToken));
        Assert.Single(await _repository.GetByVideoAsync("new-outside", cancellationToken));
        Assert.Equal(
            2,
            (await _repository.GetByVideoAsync("vid00000000", cancellationToken)).Count
        );
        Assert.Empty(stack.Api.AudioDownloads);
        Assert.Empty(stack.Api.VideoDownloads);
    }

    [Fact]
    public async Task OpenMediaFromDatabaseLoadsIntoRamWithinLimitAndUpdatesLastAccess()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var stack = CreateStack(store: new YouTubeMediaCacheStore(ramMaxBytes: 8));
        await SaveFileAsync(
            "track-a",
            YouTubeMediaKind.Audio,
            "aaaa"u8.ToArray(),
            cancellationToken
        );
        await SaveFileAsync(
            "track-c",
            YouTubeMediaKind.Audio,
            "cccc"u8.ToArray(),
            cancellationToken
        );
        await SaveFileAsync(
            "track-d",
            YouTubeMediaKind.Audio,
            "dddd"u8.ToArray(),
            cancellationToken
        );
        var old = DateTimeOffset.Parse("2025-01-01T00:00:00Z");
        await SetLastAccessAsync("track-a", YouTubeMediaKind.Audio, old, cancellationToken);

        stack.Store.Write("track-c", YouTubeMediaKind.Audio, CreateBuffer("cccc"), "140", "m4a");
        stack.Store.Write("track-d", YouTubeMediaKind.Audio, CreateBuffer("dddd"), "140", "m4a");

        var opened = await stack.Cache.OpenMediaAsync(
            "track-a",
            YouTubeMediaKind.Audio,
            cancellationToken
        );

        Assert.NotNull(opened);
        Assert.Equal("aaaa", await ReadAllAsync(opened, cancellationToken));
        Assert.True(stack.Store.Contains("track-a", YouTubeMediaKind.Audio));
        Assert.False(stack.Store.Contains("track-c", YouTubeMediaKind.Audio));
        Assert.True(stack.Store.Contains("track-d", YouTubeMediaKind.Audio));
        Assert.Equal(8, stack.Store.TotalBytes);
        var record = Assert.Single(await _repository.GetByVideoAsync("track-a", cancellationToken));
        Assert.True(record.LastAccessUtc > old);
    }

    [Fact]
    public async Task OpenMediaFromRamUpdatesDatabaseLastAccessForWholeTrack()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var stack = CreateStack(store: new YouTubeMediaCacheStore(ramMaxBytes: 1024));
        await SaveFileAsync(
            "track-a",
            YouTubeMediaKind.Audio,
            "aaaa"u8.ToArray(),
            cancellationToken
        );
        await SaveFileAsync(
            "track-a",
            YouTubeMediaKind.Video,
            "vvvv"u8.ToArray(),
            cancellationToken
        );
        var old = DateTimeOffset.Parse("2025-01-01T00:00:00Z");
        await SetLastAccessAsync("track-a", YouTubeMediaKind.Audio, old, cancellationToken);
        await SetLastAccessAsync("track-a", YouTubeMediaKind.Video, old, cancellationToken);
        stack.Store.Write("track-a", YouTubeMediaKind.Audio, CreateBuffer("aaaa"), "140", "m4a");

        var opened = await stack.Cache.OpenMediaAsync(
            "track-a",
            YouTubeMediaKind.Audio,
            cancellationToken
        );

        Assert.NotNull(opened);
        Assert.Equal("aaaa", await ReadAllAsync(opened, cancellationToken));
        var records = await _repository.GetByVideoAsync("track-a", cancellationToken);
        Assert.Equal(2, records.Count);
        Assert.All(records, record => Assert.True(record.LastAccessUtc > old));
    }

    [Fact]
    public async Task EnsureAndGetStatusConsiderRamOnlyTrack()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var stack = CreateStack();
        stack.Store.Write(
            "track-ram",
            YouTubeMediaKind.Audio,
            CreateBuffer("ram-data"),
            "140",
            "m4a"
        );

        var ensured = await stack.Cache.EnsureAsync(
            "track-ram",
            "https://www.youtube.com/watch?v=track-ram",
            wantVideo: false,
            cancellationToken
        );

        Assert.Equal("ready", ensured.Status);
        Assert.Equal("audio", ensured.MediaKind);
        Assert.Equal("/api/SoundRequest/cache/track-ram/audio.m4a", ensured.MediaUrl);
        var status = await stack.Cache.GetStatusAsync("track-ram", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("ready", status.Status);
        Assert.Empty(await _repository.GetAllAsync(cancellationToken));
    }

    [Fact]
    public async Task RamOnlyTrackIsNotReadyAfterRestartAndDownloadsOnDemand()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var beforeRestart = CreateStack();
        beforeRestart.Store.Write(
            "vid00000000",
            YouTubeMediaKind.Audio,
            CreateBuffer("ram-only"),
            "140",
            "m4a"
        );
        var initial = await beforeRestart.Cache.EnsureAsync(
            "vid00000000",
            "https://www.youtube.com/watch?v=vid00000000",
            wantVideo: false,
            cancellationToken
        );
        Assert.Equal("ready", initial.Status);

        var afterRestart = CreateStack();
        Assert.Null(await afterRestart.Cache.GetStatusAsync("vid00000000", cancellationToken));
        Assert.Null(
            await afterRestart.Cache.OpenMediaAsync(
                "vid00000000",
                YouTubeMediaKind.Audio,
                cancellationToken
            )
        );

        await AddQueueAsync(cancellationToken, "vid00000000");
        await afterRestart.Worker.ReconcileAsync(cancellationToken);

        Assert.Equal(["vid00000000"], afterRestart.Api.AudioDownloads);
        Assert.Equal(["vid00000000"], afterRestart.Api.VideoDownloads);
        Assert.Equal(
            2,
            (await _repository.GetByVideoAsync("vid00000000", cancellationToken)).Count
        );
        var status = await afterRestart.Cache.GetStatusAsync("vid00000000", cancellationToken);
        Assert.NotNull(status);
        Assert.Equal("ready", status.Status);
        Assert.Equal("video", status.MediaKind);
    }

    private TestStack CreateStack(
        YouTubeCacheOptions? options = null,
        YouTubeMediaCacheStore? store = null
    )
    {
        options ??= CreateOptions();
        store ??= new YouTubeMediaCacheStore(options);
        var relay = new YouTubeCacheRelay();
        var cache = new YouTubeMediaCacheService(
            _repository,
            store,
            new MutableOptionsMonitor<YouTubeCacheOptions>(options),
            relay
        );
        var api = new RecordingYouTubeApi();
        var worker = new YouTubeCacheWindowWorker(
            _factory,
            _repository,
            store,
            cache,
            relay,
            api,
            new Mock<IYtDlpMediaApi>().Object,
            new MutableOptionsMonitor<YouTubeCacheOptions>(options),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeCacheWindowWorker>.Instance
        );

        return new TestStack(cache, store, relay, worker, api);
    }

    private YouTubeCacheOptions CreateOptions(string? dbSizeMb = null)
    {
        return new YouTubeCacheOptions
        {
            WorkDirectory = _workDirectory,
            ChunkSizeBytes = 4,
            RetryCount = 0,
            PersistentWindowTracks = 4,
            MemoryWindowTracks = 2,
            PublicPathPrefix = "/api/SoundRequest/cache",
            VideoMaxHeight = 1080,
            DbSizeMb = dbSizeMb ?? "4096",
            RamSizeMb = "1024",
        };
    }

    private async Task AddQueueAsync(CancellationToken cancellationToken, params string[] videoIds)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        await db.QueueItems.ExecuteDeleteAsync(cancellationToken);
        await db.Tracks.ExecuteDeleteAsync(cancellationToken);
        for (var index = 0; index < videoIds.Length; index++)
        {
            var videoId = videoIds[index];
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

    private async Task SaveFileAsync(
        string videoId,
        YouTubeMediaKind kind,
        byte[] content,
        CancellationToken cancellationToken
    )
    {
        await SaveFileWithLimitAsync(
            videoId,
            kind,
            content,
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
    }

    private async Task<IReadOnlyList<string>> SaveFileWithLimitAsync(
        string videoId,
        YouTubeMediaKind kind,
        byte[] content,
        long dbMaxBytes,
        IReadOnlySet<string>? protectedVideoIds,
        CancellationToken cancellationToken
    )
    {
        var path = Path.GetTempFileName();
        await File.WriteAllBytesAsync(path, content, cancellationToken);
        try
        {
            return await _repository.SaveAsync(
                videoId,
                kind,
                kind == YouTubeMediaKind.Video ? "mp4" : "m4a",
                kind == YouTubeMediaKind.Video ? "609" : "140",
                path,
                chunkSizeBytes: 4,
                dbMaxBytes,
                protectedVideoIds,
                cancellationToken
            );
        }
        finally
        {
            File.Delete(path);
        }
    }

    private async Task InsertMetadataAsync(
        string videoId,
        YouTubeMediaKind kind,
        long totalBytes,
        DateTimeOffset lastAccessUtc,
        CancellationToken cancellationToken
    )
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        db.YouTubeCacheMedia.Add(
            new YouTubeCacheMedia
            {
                VideoId = videoId,
                Kind = kind,
                Container = "m4a",
                FormatId = "140",
                TotalBytes = totalBytes,
                UpdatedAtUtc = lastAccessUtc,
                LastAccessUtc = lastAccessUtc,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SetLastAccessAsync(
        string videoId,
        YouTubeMediaKind kind,
        DateTimeOffset lastAccessUtc,
        CancellationToken cancellationToken
    )
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        await db
            .YouTubeCacheMedia.Where(media => media.VideoId == videoId && media.Kind == kind)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(media => media.LastAccessUtc, lastAccessUtc),
                cancellationToken
            );
    }

    private static ChunkedBuffer CreateBuffer(string content)
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 4);
        buffer.Append(Encoding.ASCII.GetBytes(content));
        buffer.Complete();
        return buffer;
    }

    private static async Task<string> ReadAllAsync(
        YouTubeCachedMedia media,
        CancellationToken cancellationToken
    )
    {
        await using var stream = media.Stream;
        using var reader = new StreamReader(stream, Encoding.ASCII);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private sealed record TestStack(
        YouTubeMediaCacheService Cache,
        YouTubeMediaCacheStore Store,
        YouTubeCacheRelay Relay,
        YouTubeCacheWindowWorker Worker,
        RecordingYouTubeApi Api
    );

    private sealed class RecordingYouTubeApi : IYouTubeApi
    {
        public List<string> AudioDownloads { get; } = [];

        public List<string> VideoDownloads { get; } = [];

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
            AudioDownloads.Add(videoId);
            File.WriteAllBytes(filePath, Encoding.ASCII.GetBytes($"audio-{videoId}"));
            return Task.CompletedTask;
        }

        public Task<string?> DownloadVideoAsync(
            string videoId,
            YouTubeVideoStream stream,
            string filePath,
            CancellationToken cancellationToken = default
        )
        {
            VideoDownloads.Add(videoId);
            File.WriteAllBytes(filePath, Encoding.ASCII.GetBytes($"video-{videoId}"));
            return Task.FromResult<string?>("mp4");
        }
    }
}
