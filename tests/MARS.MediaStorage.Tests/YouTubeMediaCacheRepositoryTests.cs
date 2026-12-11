using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Infrastructure.Postgres.YouTubeCache;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Репозиторий кеша YouTube проверяется на настоящем PostgreSQL и настоящих
/// миграциях сервиса: таблица, конвертация enum и timestamptz ведут себя
/// иначе, чем в обходном провайдере.
/// </summary>
public sealed class YouTubeMediaCacheRepositoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AddGetAndUpdateRoundTrip()
    {
        using var context = new StorageTestContext();
        var cancellationToken = TestContext.Current.CancellationToken;
        await WarmDatabaseAsync(context, cancellationToken);

        var repository = new YouTubeMediaCacheRepository(context.Factory);
        var entry = CreateEntry("video-1");

        await repository.AddAsync(entry, cancellationToken);

        var loaded = await repository.GetAsync("video-1", cancellationToken);
        Assert.NotNull(loaded);
        Assert.Equal("https://youtu.be/video-1", loaded.Url);
        Assert.Equal(YouTubeMediaCacheStatus.Queued, loaded.AudioStatus);
        Assert.Equal(YouTubeMediaCacheStatus.None, loaded.VideoStatus);

        loaded.AudioStatus = YouTubeMediaCacheStatus.Ready;
        loaded.AudioBytes = 4096;
        loaded.AudioFormatId = "140";
        loaded.AudioContainer = "webm";
        loaded.UpdatedAtUtc = Now.AddMinutes(1);
        await repository.UpdateAsync(loaded, cancellationToken);

        var updated = await repository.GetAsync("video-1", cancellationToken);
        Assert.NotNull(updated);
        Assert.Equal(YouTubeMediaCacheStatus.Ready, updated.AudioStatus);
        Assert.Equal(4096, updated.AudioBytes);
        Assert.Equal("140", updated.AudioFormatId);
        Assert.Equal("webm", updated.AudioContainer);
        Assert.Equal(Now.AddMinutes(1), updated.UpdatedAtUtc);
    }

    [Fact]
    public async Task ConcurrentUpdatesMergeInsteadOfOverwritingNewerState()
    {
        using var context = new StorageTestContext();
        var cancellationToken = TestContext.Current.CancellationToken;
        await WarmDatabaseAsync(context, cancellationToken);

        var repository = new YouTubeMediaCacheRepository(context.Factory);
        await repository.AddAsync(CreateEntry("video-1"), cancellationToken);

        // Два независимых снимка одной строки: оба прочитаны до записи.
        var accessOnly = await repository.GetAsync("video-1", cancellationToken);
        var statusUpdate = await repository.GetAsync("video-1", cancellationToken);
        Assert.NotNull(accessOnly);
        Assert.NotNull(statusUpdate);

        accessOnly.LastAccessUtc = Now.AddMinutes(5);
        await repository.UpdateAsync(accessOnly, cancellationToken);

        statusUpdate.AudioStatus = YouTubeMediaCacheStatus.Ready;
        statusUpdate.AudioBytes = 8192;
        statusUpdate.AudioFormatId = "140";
        await repository.UpdateAsync(statusUpdate, cancellationToken);

        var updated = await repository.GetAsync("video-1", cancellationToken);
        Assert.NotNull(updated);
        Assert.Equal(YouTubeMediaCacheStatus.Ready, updated.AudioStatus);
        Assert.Equal(8192, updated.AudioBytes);
        Assert.Equal("140", updated.AudioFormatId);
        Assert.Equal(Now.AddMinutes(5), updated.LastAccessUtc);
    }

    [Fact]
    public async Task GetReturnsNullForUnknownVideo()
    {
        using var context = new StorageTestContext();
        var cancellationToken = TestContext.Current.CancellationToken;
        await WarmDatabaseAsync(context, cancellationToken);

        var repository = new YouTubeMediaCacheRepository(context.Factory);

        Assert.Null(await repository.GetAsync("missing", cancellationToken));
    }

    [Fact]
    public async Task ResetMarksInFlightAndReadyEntriesEvictedButKeepsFailures()
    {
        using var context = new StorageTestContext();
        var cancellationToken = TestContext.Current.CancellationToken;
        await WarmDatabaseAsync(context, cancellationToken);

        var repository = new YouTubeMediaCacheRepository(context.Factory);

        var ready = CreateEntry("ready");
        ready.AudioStatus = YouTubeMediaCacheStatus.Ready;
        ready.VideoStatus = YouTubeMediaCacheStatus.Queued;
        ready.AudioBytes = 1024;
        ready.VideoBytes = 2048;
        ready.FailureReason = "старая причина";
        await repository.AddAsync(ready, cancellationToken);

        var failed = CreateEntry("failed");
        failed.AudioStatus = YouTubeMediaCacheStatus.Failed;
        failed.FailureReason = "Не удалось скачать.";
        await repository.AddAsync(failed, cancellationToken);

        var resetCount = await repository.ResetToEvictedAsync(Now.AddHours(1), cancellationToken);

        Assert.Equal(1, resetCount);

        var resetReady = await repository.GetAsync("ready", cancellationToken);
        Assert.NotNull(resetReady);
        Assert.Equal(YouTubeMediaCacheStatus.Evicted, resetReady.AudioStatus);
        Assert.Equal(YouTubeMediaCacheStatus.Evicted, resetReady.VideoStatus);
        Assert.Equal(0, resetReady.AudioBytes);
        Assert.Equal(0, resetReady.VideoBytes);
        Assert.Null(resetReady.FailureReason);
        Assert.Equal(Now.AddHours(1), resetReady.UpdatedAtUtc);

        var stillFailed = await repository.GetAsync("failed", cancellationToken);
        Assert.NotNull(stillFailed);
        Assert.Equal(YouTubeMediaCacheStatus.Failed, stillFailed.AudioStatus);
        Assert.Equal("Не удалось скачать.", stillFailed.FailureReason);
    }

    private static async Task WarmDatabaseAsync(
        StorageTestContext context,
        CancellationToken cancellationToken
    )
    {
        await using var db = await context.Factory.CreateDbContextAsync(cancellationToken);
        Assert.NotNull(db);
    }

    private static YouTubeMediaCacheEntry CreateEntry(string videoId) =>
        new()
        {
            VideoId = videoId,
            Url = $"https://youtu.be/{videoId}",
            Title = "Тестовый ролик",
            AudioStatus = YouTubeMediaCacheStatus.Queued,
            LastAccessUtc = Now,
            CreatedAtUtc = Now,
            UpdatedAtUtc = Now,
        };
}
