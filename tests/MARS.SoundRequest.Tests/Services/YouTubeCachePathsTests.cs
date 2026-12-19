using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Tests.Services;

public sealed class YouTubeCachePathsTests
{
    [Fact]
    public void OpusIsServedAsOggAudio()
    {
        Assert.Equal("opus", YouTubeCachePaths.Extension(YouTubeMediaKind.Audio, "opus"));
        Assert.Equal("audio/ogg", YouTubeCachePaths.ContentType(YouTubeMediaKind.Audio, "opus"));
    }

    [Theory]
    [InlineData(YouTubeMediaKind.Audio, "m4a", "audio/mp4")]
    [InlineData(YouTubeMediaKind.Audio, "webm", "audio/webm")]
    [InlineData(YouTubeMediaKind.Audio, "mp3", "audio/mpeg")]
    [InlineData(YouTubeMediaKind.Audio, "flac", "audio/flac")]
    [InlineData(YouTubeMediaKind.Video, "mp4", "video/mp4")]
    [InlineData(YouTubeMediaKind.Video, "webm", "video/webm")]
    [InlineData(YouTubeMediaKind.Video, "mkv", "video/x-matroska")]
    public void KnownContainerMapsExtensionToMime(
        YouTubeMediaKind kind,
        string container,
        string expected
    )
    {
        Assert.Equal(container, YouTubeCachePaths.Extension(kind, container));
        Assert.Equal(expected, YouTubeCachePaths.ContentType(kind, container));
    }

    [Fact]
    public void PathsBuildRelativeUrlWithDefaultPrefix()
    {
        Assert.Equal("mp4", YouTubeCachePaths.DefaultExtension(YouTubeMediaKind.Video));
        Assert.Equal("m4a", YouTubeCachePaths.DefaultExtension(YouTubeMediaKind.Audio));
        Assert.Equal("video.mp4", YouTubeCachePaths.FileName(YouTubeMediaKind.Video, null));
        Assert.Equal("audio.flac", YouTubeCachePaths.FileName(YouTubeMediaKind.Audio, "flac"));
        Assert.Equal("audio.m4a", YouTubeCachePaths.FileName(YouTubeMediaKind.Audio, "unknown"));
        Assert.Equal("video", YouTubeCachePaths.KindName(YouTubeMediaKind.Video));
        Assert.Equal(
            "/api/SoundRequest/cache/dQw4w9WgXcQ/video.webm",
            YouTubeCachePaths.MediaUrl(
                "/api/SoundRequest/cache/",
                "dQw4w9WgXcQ",
                YouTubeMediaKind.Video,
                ".WEBM/ignored"
            )
        );
        Assert.Equal(
            "/api/SoundRequest/cache/dQw4w9WgXcQ/audio.m4a",
            YouTubeCachePaths.MediaUrl("", "dQw4w9WgXcQ", YouTubeMediaKind.Audio)
        );
        Assert.Null(YouTubeCachePaths.NormalizeContainer("   "));
    }
}
