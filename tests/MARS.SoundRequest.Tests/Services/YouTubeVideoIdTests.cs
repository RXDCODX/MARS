using MARS.Platform.Infrastructure.YouTube;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Разбор ссылки YouTube жил в удалённом oEmbed-резолвере; теперь сервис
/// использует общий <see cref="YouTubeVideoId" />.
/// </summary>
public class YouTubeVideoIdTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    public void VideoIdIsExtractedFromEveryLinkForm(string url, string expected)
    {
        Assert.True(YouTubeVideoId.TryExtract(url, out var videoId));
        Assert.Equal(expected, videoId);
    }

    [Theory]
    [InlineData("https://example.test/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/feed/subscriptions")]
    [InlineData("не ссылка")]
    [InlineData("")]
    [InlineData(null)]
    public void ForeignLinkHasNoVideoId(string? url)
    {
        Assert.False(YouTubeVideoId.TryExtract(url, out _));
    }
}
