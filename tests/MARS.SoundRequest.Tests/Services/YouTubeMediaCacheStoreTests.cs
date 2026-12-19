using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

namespace MARS.SoundRequest.Tests.Services;

public sealed class YouTubeMediaCacheStoreTests
{
    [Fact]
    public void WriteOpenReplaceRemovePruneAndClear()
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

        store.Prune(new HashSet<string>(StringComparer.Ordinal) { "video-1" });
        Assert.True(store.Contains("video-1", YouTubeMediaKind.Audio));
        Assert.False(store.Contains("video-2", YouTubeMediaKind.Audio));

        store.Remove("video-1");
        Assert.False(store.Contains("video-1", YouTubeMediaKind.Audio));
        Assert.False(store.Contains("video-1", YouTubeMediaKind.Video));
        Assert.Equal(0, store.TotalBytes);

        store.Write("video-3", YouTubeMediaKind.Audio, CreateBuffer("data"), "5");
        store.Clear();
        Assert.Equal(0, store.TotalBytes);
    }

    private static ChunkedBuffer CreateBuffer(string content)
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 4);
        buffer.Append(System.Text.Encoding.ASCII.GetBytes(content));
        buffer.Complete();
        return buffer;
    }
}
