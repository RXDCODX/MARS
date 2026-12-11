using MARS.MediaStorage.Application.YouTubeCache;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.MediaStorage.Tests;

public sealed class YouTubeMediaCacheStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void WriteAndOpenReturnsSameBytes()
    {
        var (store, _) = CreateStore(budgetBytes: 1024);
        var buffer = CreateBuffer("audio-data");

        store.Write("video-1", YouTubeMediaKind.Audio, buffer, "140", "webm");

        var opened = store.TryOpen("video-1", YouTubeMediaKind.Audio);
        Assert.NotNull(opened);
        Assert.Equal(buffer.Length, opened.Length);
        Assert.Equal("audio-data"u8.ToArray(), ReadAll(opened.Stream));
        Assert.Equal("140", opened.FormatId);
        Assert.Equal("webm", opened.Container);
    }

    [Fact]
    public void TryOpenForUnknownEntryReturnsNull()
    {
        var (store, _) = CreateStore(budgetBytes: 1024);

        Assert.Null(store.TryOpen("missing", YouTubeMediaKind.Video));
    }

    [Fact]
    public void WriteReplacesExistingValueOfSameKind()
    {
        var (store, _) = CreateStore(budgetBytes: 1024);

        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("first"), "1");
        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("second"), "2");

        var opened = store.TryOpen("video-1", YouTubeMediaKind.Audio);
        Assert.NotNull(opened);
        Assert.Equal("second"u8.ToArray(), ReadAll(opened.Stream));
        Assert.Equal("second"u8.Length, store.TotalBytes);
    }

    [Fact]
    public void EvictsLeastRecentlyUsedUnpinnedEntry()
    {
        var (store, time) = CreateStore(budgetBytes: 10, pinWindowMinutes: 1);
        store.Write("old", YouTubeMediaKind.Audio, CreateBuffer("aaaaaa"), "1");

        time.Advance(TimeSpan.FromMinutes(2));
        store.Write("new", YouTubeMediaKind.Audio, CreateBuffer("bbbbbb"), "2");

        Assert.Null(store.TryOpen("old", YouTubeMediaKind.Audio));
        Assert.NotNull(store.TryOpen("new", YouTubeMediaKind.Audio));
        Assert.Equal(6, store.TotalBytes);
    }

    [Fact]
    public void AccessRenewsPinAndPreventsEviction()
    {
        var (store, time) = CreateStore(budgetBytes: 10, pinWindowMinutes: 10);
        store.Write("current", YouTubeMediaKind.Audio, CreateBuffer("aaaaaa"), "1");

        time.Advance(TimeSpan.FromMinutes(9));
        Assert.NotNull(store.TryOpen("current", YouTubeMediaKind.Audio));

        // К этому моменту исходный пин почти истёк, но обращение его продлило.
        time.Advance(TimeSpan.FromMinutes(2));

        var exception = Assert.Throws<InvalidOperationException>(() =>
            store.Write("next", YouTubeMediaKind.Audio, CreateBuffer("bbbbbb"), "2")
        );

        Assert.Contains("закреплены", exception.Message);
        Assert.NotNull(store.TryOpen("current", YouTubeMediaKind.Audio));
        Assert.Equal(6, store.TotalBytes);
    }

    [Fact]
    public void RefusesWriteWhenEveryEntryIsPinned()
    {
        var (store, time) = CreateStore(budgetBytes: 6, pinWindowMinutes: 10);
        store.Write("current", YouTubeMediaKind.Audio, CreateBuffer("aaaaaa"), "1");
        time.Advance(TimeSpan.FromMinutes(1));

        Assert.Throws<InvalidOperationException>(() =>
            store.Write("next", YouTubeMediaKind.Audio, CreateBuffer("bbbbbb"), "2")
        );

        Assert.Equal(6, store.TotalBytes);
    }

    [Fact]
    public void RejectsFileLargerThanWholeBudget()
    {
        var (store, _) = CreateStore(budgetBytes: 3);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            store.Write("video-1", YouTubeMediaKind.Video, CreateBuffer("1234"), "1")
        );

        Assert.Contains("не помещается", exception.Message);
        Assert.Equal(0, store.TotalBytes);
    }

    [Fact]
    public void EvictionPrefersOldestUnpinnedEntry()
    {
        var (store, time) = CreateStore(budgetBytes: 12, pinWindowMinutes: 1);
        store.Write("a", YouTubeMediaKind.Audio, CreateBuffer("aaaa"), "1");

        time.Advance(TimeSpan.FromMinutes(2));
        store.Write("b", YouTubeMediaKind.Audio, CreateBuffer("bbbb"), "2");

        time.Advance(TimeSpan.FromMinutes(2));
        store.Write("c", YouTubeMediaKind.Audio, CreateBuffer("cccc"), "3");

        // Бюджет 12, каждая запись по 4: помещаются все три, порядок не важен.
        Assert.Equal(12, store.TotalBytes);

        time.Advance(TimeSpan.FromMinutes(2));
        store.Write("d", YouTubeMediaKind.Audio, CreateBuffer("dddd"), "4");

        Assert.Null(store.TryOpen("a", YouTubeMediaKind.Audio));
        Assert.NotNull(store.TryOpen("b", YouTubeMediaKind.Audio));
        Assert.NotNull(store.TryOpen("c", YouTubeMediaKind.Audio));
        Assert.NotNull(store.TryOpen("d", YouTubeMediaKind.Audio));
        Assert.Equal(12, store.TotalBytes);
    }

    [Fact]
    public void RemoveClearsBothKindsAndClearResetsStatistics()
    {
        var (store, _) = CreateStore(budgetBytes: 1024);
        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("audio"), "1");
        store.Write("video-1", YouTubeMediaKind.Video, CreateBuffer("video"), "2");
        store.Write("video-2", YouTubeMediaKind.Audio, CreateBuffer("other"), "3");

        store.Remove("video-1");

        Assert.Null(store.TryOpen("video-1", YouTubeMediaKind.Audio));
        Assert.Null(store.TryOpen("video-1", YouTubeMediaKind.Video));
        Assert.NotNull(store.TryOpen("video-2", YouTubeMediaKind.Audio));

        var statistics = store.GetStatistics();
        Assert.Equal(1, statistics.EntryCount);
        Assert.Equal(5, statistics.TotalBytes);
        Assert.Equal(1024, statistics.BudgetBytes);

        store.Clear();

        Assert.Equal(0, store.TotalBytes);
        Assert.Equal(0, store.GetStatistics().EntryCount);
    }

    private static (YouTubeMediaCacheStore Store, FakeTimeProvider Time) CreateStore(
        long budgetBytes,
        int pinWindowMinutes = 10
    )
    {
        var time = new FakeTimeProvider(Now);
        var store = new YouTubeMediaCacheStore(
            Options.Create(
                new YouTubeCacheOptions
                {
                    BudgetBytes = budgetBytes,
                    ChunkSizeBytes = 4,
                    PinWindowMinutes = pinWindowMinutes,
                }
            ),
            time,
            NullLogger<YouTubeMediaCacheStore>.Instance
        );

        return (store, time);
    }

    private static ChunkedBuffer CreateBuffer(string content)
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 4);
        buffer.Append(System.Text.Encoding.ASCII.GetBytes(content));
        buffer.Complete();
        return buffer;
    }

    private static byte[] ReadAll(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
