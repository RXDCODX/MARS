using MARS.MediaStorage.Application.YouTubeCache;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Расширение файла кеша и MIME обязаны совпадать: браузер доверяет
/// Content-Type, а не догадывается по содержимому.
/// </summary>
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

    [Theory]
    [InlineData(YouTubeMediaKind.Audio, "flac", "m4a", "audio/mp4")]
    [InlineData(YouTubeMediaKind.Video, "flac", "mp4", "video/mp4")]
    public void UnknownContainerFallsBackToMatchingDefaultPair(
        YouTubeMediaKind kind,
        string container,
        string expectedExtension,
        string expectedContentType
    )
    {
        Assert.Equal(expectedExtension, YouTubeCachePaths.Extension(kind, container));
        Assert.Equal(expectedContentType, YouTubeCachePaths.ContentType(kind, container));
    }
}
