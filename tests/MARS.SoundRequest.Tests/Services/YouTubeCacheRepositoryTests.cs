using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;
using MARS.SoundRequest.Tests.Grpc;
using Microsoft.EntityFrameworkCore;
using AudioKind = MARS.SoundRequest.Domain.Entities.YouTubeMediaKind;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>Чанки кеша YouTube пишутся и читаются через PostgreSQL построчно.</summary>
public sealed class YouTubeCacheRepositoryTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task SaveReadAndDeleteMediaChunks()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new YouTubeCacheRepository(_factory);
        var tempFile = Path.GetTempFileName();
        var bytes = "0123456789"u8.ToArray();
        await File.WriteAllBytesAsync(tempFile, bytes, cancellationToken);

        try
        {
            await repository.SaveAsync(
                "video-1",
                AudioKind.Audio,
                "m4a",
                "140",
                tempFile,
                chunkSizeBytes: 4,
                cancellationToken
            );

            var records = await repository.GetByVideoAsync("video-1", cancellationToken);
            var record = Assert.Single(records);
            Assert.Equal(AudioKind.Audio, record.Kind);
            Assert.Equal("m4a", record.Container);
            Assert.Equal("140", record.FormatId);
            Assert.Equal(bytes.Length, record.TotalBytes);
            Assert.True(record.LastAccessUtc > DateTimeOffset.UtcNow.AddMinutes(-1));

            await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
            {
                var chunkCount = await db
                    .YouTubeCacheChunks.Where(chunk => chunk.VideoId == "video-1")
                    .CountAsync(cancellationToken);
                Assert.Equal(3, chunkCount);
            }

            var buffer = await repository.ReadBufferAsync(
                "video-1",
                AudioKind.Audio,
                chunkSizeBytes: 4,
                cancellationToken
            );
            Assert.NotNull(buffer);
            await using var stream = new Application.YouTubeCache.ChunkedBufferStream(buffer);
            using var reader = new MemoryStream();
            await stream.CopyToAsync(reader, cancellationToken);
            Assert.Equal(bytes, reader.ToArray());

            await repository.DeleteVideoAsync("video-1", cancellationToken);
            Assert.Empty(await repository.GetByVideoAsync("video-1", cancellationToken));
            Assert.Null(
                await repository.ReadBufferAsync(
                    "video-1",
                    AudioKind.Audio,
                    chunkSizeBytes: 4,
                    cancellationToken
                )
            );
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task SaveEvictsOldestUnprotectedTrackWholeByFreshestKindAccess()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new YouTubeCacheRepository(_factory);
        await SaveTrackAsync(repository, "track-a", 4, cancellationToken);
        await SaveTrackAsync(repository, "track-b", 4, cancellationToken);
        await SaveTrackAsync(repository, "track-c", 4, cancellationToken);

        await SetLastAccessAsync(
            "track-a",
            AudioKind.Audio,
            DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
            cancellationToken
        );
        await SetLastAccessAsync(
            "track-a",
            AudioKind.Video,
            DateTimeOffset.Parse("2026-01-04T00:00:00Z"),
            cancellationToken
        );
        await SetLastAccessAsync(
            "track-b",
            AudioKind.Audio,
            DateTimeOffset.Parse("2026-01-02T00:00:00Z"),
            cancellationToken
        );
        await SetLastAccessAsync(
            "track-b",
            AudioKind.Video,
            DateTimeOffset.Parse("2026-01-03T00:00:00Z"),
            cancellationToken
        );
        await SetLastAccessAsync(
            "track-c",
            AudioKind.Audio,
            DateTimeOffset.Parse("2026-01-05T00:00:00Z"),
            cancellationToken
        );

        // Сумма 24 байта; новый файл 4 байта не помещается, вытесняется
        // track-b (его свежайший вид 03.01 старше свежайшего вида track-a 04.01).
        var evicted = await SaveFileAsync(
            repository,
            "track-d",
            AudioKind.Audio,
            "dddd"u8.ToArray(),
            dbMaxBytes: 24,
            protectedVideoIds: new HashSet<string>(StringComparer.Ordinal),
            cancellationToken
        );

        Assert.Equal(["track-b"], evicted);
        Assert.Empty(await repository.GetByVideoAsync("track-b", cancellationToken));
        Assert.Null(
            await repository.ReadBufferAsync("track-b", AudioKind.Audio, 4, cancellationToken)
        );
        Assert.Equal(2, (await repository.GetByVideoAsync("track-a", cancellationToken)).Count);
        Assert.Equal(2, (await repository.GetByVideoAsync("track-c", cancellationToken)).Count);
        Assert.Single(await repository.GetByVideoAsync("track-d", cancellationToken));
    }

    [Fact]
    public async Task SaveAccountsForReplacedKindOfSameTrack()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new YouTubeCacheRepository(_factory);
        await SaveFileAsync(
            repository,
            "track-a",
            AudioKind.Audio,
            "aaaa"u8.ToArray(),
            dbMaxBytes: 8,
            protectedVideoIds: null,
            cancellationToken
        );
        await SaveFileAsync(
            repository,
            "track-b",
            AudioKind.Audio,
            "bbbb"u8.ToArray(),
            dbMaxBytes: 8,
            protectedVideoIds: null,
            cancellationToken
        );

        var replaced = await SaveFileAsync(
            repository,
            "track-a",
            AudioKind.Audio,
            "cccc"u8.ToArray(),
            dbMaxBytes: 8,
            protectedVideoIds: null,
            cancellationToken
        );

        Assert.Empty(replaced);
        Assert.Single(await repository.GetByVideoAsync("track-b", cancellationToken));
    }

    [Fact]
    public async Task SaveProtectsWindowAndAllowsSoftLimitExceed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new YouTubeCacheRepository(_factory);
        await SaveFileAsync(
            repository,
            "track-a",
            AudioKind.Audio,
            "aaaa"u8.ToArray(),
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
        await SaveFileAsync(
            repository,
            "track-a",
            AudioKind.Video,
            "vvvv"u8.ToArray(),
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
        await SaveFileAsync(
            repository,
            "track-b",
            AudioKind.Audio,
            "bbbb"u8.ToArray(),
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
        await SetLastAccessAsync(
            "track-b",
            AudioKind.Audio,
            DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
            cancellationToken
        );

        var evicted = await SaveFileAsync(
            repository,
            "track-c",
            AudioKind.Audio,
            "cccccccc"u8.ToArray(),
            dbMaxBytes: 12,
            protectedVideoIds: new HashSet<string>(StringComparer.Ordinal) { "track-a" },
            cancellationToken
        );

        Assert.Equal(["track-b"], evicted);
        Assert.Equal(2, (await repository.GetByVideoAsync("track-a", cancellationToken)).Count);
        Assert.Empty(await repository.GetByVideoAsync("track-b", cancellationToken));
        Assert.Equal(
            8,
            (await repository.GetByVideoAsync("track-c", cancellationToken)).Single().TotalBytes
        );
    }

    [Fact]
    public async Task TrimToLimitEvictsUnprotectedUntilOnlyProtectedRemain()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new YouTubeCacheRepository(_factory);
        await SaveFileAsync(
            repository,
            "track-a",
            AudioKind.Audio,
            "aaaa"u8.ToArray(),
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
        await SaveFileAsync(
            repository,
            "track-b",
            AudioKind.Audio,
            "bbbb"u8.ToArray(),
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
        await SaveFileAsync(
            repository,
            "track-c",
            AudioKind.Audio,
            "cccc"u8.ToArray(),
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
        await SetLastAccessAsync(
            "track-a",
            AudioKind.Audio,
            DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
            cancellationToken
        );
        await SetLastAccessAsync(
            "track-b",
            AudioKind.Audio,
            DateTimeOffset.Parse("2026-01-02T00:00:00Z"),
            cancellationToken
        );
        await SetLastAccessAsync(
            "track-c",
            AudioKind.Audio,
            DateTimeOffset.Parse("2026-01-03T00:00:00Z"),
            cancellationToken
        );

        var evicted = await repository.TrimToLimitAsync(
            dbMaxBytes: 4,
            protectedVideoIds: new HashSet<string>(StringComparer.Ordinal) { "track-a" },
            cancellationToken
        );

        Assert.Equal(["track-b", "track-c"], evicted);
        Assert.Single(await repository.GetByVideoAsync("track-a", cancellationToken));
        Assert.Empty(await repository.GetByVideoAsync("track-b", cancellationToken));
        Assert.Empty(await repository.GetByVideoAsync("track-c", cancellationToken));
    }

    [Fact]
    public async Task TouchLastAccessUpdatesTimestampOnly()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new YouTubeCacheRepository(_factory);
        await SaveFileAsync(
            repository,
            "track-a",
            AudioKind.Audio,
            "aaaa"u8.ToArray(),
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
        var old = DateTimeOffset.Parse("2025-01-01T00:00:00Z");
        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await db
                .YouTubeCacheMedia.Where(media => media.VideoId == "track-a")
                .ExecuteUpdateAsync(
                    setters =>
                        setters
                            .SetProperty(media => media.LastAccessUtc, old)
                            .SetProperty(media => media.UpdatedAtUtc, old),
                    cancellationToken
                );
        }

        await repository.TouchLastAccessAsync("track-a", AudioKind.Audio, cancellationToken);

        var record = Assert.Single(await repository.GetByVideoAsync("track-a", cancellationToken));
        Assert.True(record.LastAccessUtc > old);
    }

    private async Task SaveTrackAsync(
        YouTubeCacheRepository repository,
        string videoId,
        int contentSize,
        CancellationToken cancellationToken
    )
    {
        await SaveFileAsync(
            repository,
            videoId,
            AudioKind.Audio,
            Enumerable.Repeat((byte)'a', contentSize).ToArray(),
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
        await SaveFileAsync(
            repository,
            videoId,
            AudioKind.Video,
            Enumerable.Repeat((byte)'v', contentSize).ToArray(),
            dbMaxBytes: long.MaxValue,
            protectedVideoIds: null,
            cancellationToken
        );
    }

    private async Task<IReadOnlyList<string>> SaveFileAsync(
        YouTubeCacheRepository repository,
        string videoId,
        AudioKind kind,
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
            return await repository.SaveAsync(
                videoId,
                kind,
                kind == AudioKind.Video ? "mp4" : "m4a",
                kind == AudioKind.Video ? "609" : "140",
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

    private async Task SetLastAccessAsync(
        string videoId,
        AudioKind kind,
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
}
