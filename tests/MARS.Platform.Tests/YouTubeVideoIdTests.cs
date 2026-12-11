using MARS.Platform.Infrastructure.YouTube;

namespace MARS.Platform.Tests;

public class YouTubeVideoIdTests
{
    [Theory]
    [InlineData("dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?app=desktop&v=dQw4w9WgXcQ&t=10")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?t=5")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ?feature=share")]
    [InlineData("https://music.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ")]
    [InlineData("youtu.be/dQw4w9WgXcQ")]
    public void SupportedLinksAreExtracted(string value)
    {
        Assert.True(YouTubeVideoId.TryExtract(value, out var videoId));
        Assert.Equal("dQw4w9WgXcQ", videoId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=short")]
    [InlineData("https://youtu.be/")]
    [InlineData("not a link")]
    public void UnsupportedValuesAreRejected(string? value)
    {
        Assert.False(YouTubeVideoId.TryExtract(value, out var videoId));
        Assert.Empty(videoId);
    }

    [Fact]
    public void NormalizeReturnsCanonicalWatchUrl()
    {
        Assert.Equal(
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            YouTubeVideoId.Normalize("https://youtu.be/dQw4w9WgXcQ")
        );
        Assert.Null(YouTubeVideoId.Normalize("https://example.com/nothing"));
    }
}
