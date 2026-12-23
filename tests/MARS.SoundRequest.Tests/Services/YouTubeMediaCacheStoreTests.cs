using MARS.Shared.Constants.SoundRequest;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
using Microsoft.Extensions.Options;

namespace MARS.SoundRequest.Tests.Services;

public sealed class YouTubeMediaCacheStoreTests
{
    [Fact]
    public void DefaultRamLimitIs1024Mb()
    {
        var store = new YouTubeMediaCacheStore();

        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultRamSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            store.RamMaxBytes
        );
    }

    [Fact]
    public void WriteOpenReplaceRemoveAndClear()
    {
        var store = new YouTubeMediaCacheStore();

        Assert.Null(store.TryOpen("missing", YouTubeMediaKind.Audio));
        Assert.False(store.Contains("missing", YouTubeMediaKind.Audio));

        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("first"), "1", "m4a");
        var opened = store.TryOpen("video-1", YouTubeMediaKind.Audio);
        Assert.NotNull(opened);
        Assert.Equal("first"u8.Length, opened.Length);
        Assert.Equal("1", opened.FormatId);
        Assert.Equal("m4a", opened.Container);
        Assert.Equal("first"u8.Length, store.TotalBytes);

        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("second"), "2", "m4a");
        store.Write("video-1", YouTubeMediaKind.Video, CreateBuffer("video"), "3", "mp4");
        store.Write("video-2", YouTubeMediaKind.Audio, CreateBuffer("other"), "4");
        Assert.Equal("second"u8.Length + "video"u8.Length + "other"u8.Length, store.TotalBytes);

        Assert.True(
            store.TryGetMetadata(
                "video-1",
                YouTubeMediaKind.Audio,
                out var formatId,
                out var container
            )
        );
        Assert.Equal("2", formatId);
        Assert.Equal("m4a", container);

        store.Remove("video-1");
        Assert.False(store.Contains("video-1", YouTubeMediaKind.Audio));
        Assert.False(store.Contains("video-1", YouTubeMediaKind.Video));
        Assert.Equal("other"u8.Length, store.TotalBytes);

        store.Write("video-3", YouTubeMediaKind.Audio, CreateBuffer("data"), "5");
        store.Clear();
        Assert.Equal(0, store.TotalBytes);
    }

    [Fact]
    public void ByteLimitEvictsOldestTrackWholeIncludingBothKinds()
    {
        var store = new YouTubeMediaCacheStore(ramMaxBytes: 12);
        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("aaaa"), "1", "m4a");
        store.Write("video-1", YouTubeMediaKind.Video, CreateBuffer("bbbb"), "2", "mp4");
        store.Write("video-2", YouTubeMediaKind.Audio, CreateBuffer("cccc"), "3", "m4a");

        var evicted = store.Write(
            "video-3",
            YouTubeMediaKind.Audio,
            CreateBuffer("dddd"),
            "4",
            "m4a"
        );

        Assert.Equal(["video-1"], evicted);
        Assert.False(store.Contains("video-1", YouTubeMediaKind.Audio));
        Assert.False(store.Contains("video-1", YouTubeMediaKind.Video));
        Assert.True(store.Contains("video-2", YouTubeMediaKind.Audio));
        Assert.True(store.Contains("video-3", YouTubeMediaKind.Audio));
        Assert.Equal(8, store.TotalBytes);
    }

    [Fact]
    public void TryOpenExtendsLruSoUsesTrackSurvivesEviction()
    {
        var store = new YouTubeMediaCacheStore(ramMaxBytes: 8);
        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("aaaa"), "1");
        store.Write("video-2", YouTubeMediaKind.Audio, CreateBuffer("bbbb"), "2");

        Assert.NotNull(store.TryOpen("video-1", YouTubeMediaKind.Audio));

        var evicted = store.Write("video-3", YouTubeMediaKind.Audio, CreateBuffer("cccc"), "3");

        Assert.Equal(["video-2"], evicted);
        Assert.True(store.Contains("video-1", YouTubeMediaKind.Audio));
        Assert.False(store.Contains("video-2", YouTubeMediaKind.Audio));
    }

    [Fact]
    public void ProtectedWindowAndCurrentTrackSurviveSoftLimit()
    {
        var store = new YouTubeMediaCacheStore(ramMaxBytes: 8);
        store.SetProtectedVideoIds(new HashSet<string>(StringComparer.Ordinal) { "video-1" });
        store.Write("video-1", YouTubeMediaKind.Audio, CreateBuffer("aaaa"), "1");
        store.Write("video-2", YouTubeMediaKind.Audio, CreateBuffer("bbbb"), "2");

        var evicted = store.Write(
            "video-3",
            YouTubeMediaKind.Video,
            CreateBuffer("cccccccccc"),
            "3"
        );

        Assert.Equal(["video-2"], evicted);
        Assert.True(store.Contains("video-1", YouTubeMediaKind.Audio));
        Assert.True(store.Contains("video-3", YouTubeMediaKind.Video));
        Assert.Equal(14, store.TotalBytes);
    }

    /// <summary>
    /// Лимит RAM читается при каждом вытеснении: после увеличения значения в
    /// мониторе новые записи помещаются без вытеснения старых.
    /// </summary>
    [Fact]
    public void RamLimitChangeIsObservedWithoutRestart()
    {
        var monitor = new MutableOptionsMonitor<YouTubeCacheOptions>(
            new YouTubeCacheOptions { RamSizeMb = "1" }
        );
        var store = new YouTubeMediaCacheStore(monitor);

        store.Write("video-1", YouTubeMediaKind.Audio, CreateLargeBuffer(), "1");
        store.Write("video-2", YouTubeMediaKind.Audio, CreateLargeBuffer(), "2");

        // Лимит 1 МБ: две записи по 600 КБ не помещаются, старая вытеснена.
        Assert.Equal(600_000, store.TotalBytes);

        monitor.Set(new YouTubeCacheOptions { RamSizeMb = "2" });
        store.Write("video-3", YouTubeMediaKind.Audio, CreateLargeBuffer(), "3");

        // Лимит 2 МБ: обе оставшиеся записи помещаются.
        Assert.Equal(1_200_000, store.TotalBytes);
    }

    private static ChunkedBuffer CreateLargeBuffer()
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 64 * 1024);
        var data = new byte[600_000];
        Array.Fill(data, (byte)'a');
        buffer.Append(data);
        buffer.Complete();
        return buffer;
    }

    private static ChunkedBuffer CreateBuffer(string content)
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 4);
        buffer.Append(System.Text.Encoding.ASCII.GetBytes(content));
        buffer.Complete();
        return buffer;
    }
}
