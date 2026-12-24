using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Tests;

public class CookieProbeTargetFormatterTests
{
    [Fact]
    public void YouTubeWatchUrlReturnsCanonicalSafeUrlWithoutQueryOrUserinfo()
    {
        var formatted = CookieProbeTargetFormatter.Format(
            "https://user:secret@www.youtube.com:8443/watch?v=dQw4w9WgXcQ&list=PLsecret#t=10"
        );

        Assert.Equal("www.youtube.com/watch", formatted.Label);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", formatted.SafeUrl);
        Assert.DoesNotContain("secret", formatted.Label, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", formatted.SafeUrl!, StringComparison.Ordinal);
    }

    [Fact]
    public void YoutuBeShortLinkResolvesCanonicalWatchUrl()
    {
        var formatted = CookieProbeTargetFormatter.Format(
            "https://youtu.be/dQw4w9WgXcQ?si=tracking"
        );

        Assert.Equal("youtu.be/dQw4w9WgXcQ", formatted.Label);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", formatted.SafeUrl);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=short")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ1")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ%2F")]
    [InlineData("https://youtu.be/short")]
    [InlineData("http://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    public void InvalidOrUnsupportedYouTubeTargetHasNoSafeUrl(string target)
    {
        var formatted = CookieProbeTargetFormatter.Format(target);

        Assert.Null(formatted.SafeUrl);
        Assert.DoesNotContain("?", formatted.Label, StringComparison.Ordinal);
        Assert.DoesNotContain("#", formatted.Label, StringComparison.Ordinal);
    }

    [Fact]
    public void YandexMusicMirrorKeepsCleanPathOnly()
    {
        var formatted = CookieProbeTargetFormatter.Format(
            "https://music.yandex.kz/album/1/track/2?from=web#fragment"
        );

        Assert.Equal("music.yandex.kz/album/1/track/2", formatted.Label);
        Assert.Equal("https://music.yandex.kz/album/1/track/2", formatted.SafeUrl);
    }

    [Fact]
    public void UnknownHostKeepsLabelButDropsSafeUrl()
    {
        var formatted = CookieProbeTargetFormatter.Format(
            "https://example.com/path?token=secret#fragment"
        );

        Assert.Equal("example.com/path", formatted.Label);
        Assert.Null(formatted.SafeUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://")]
    public void InvalidUrlReturnsSafeStubWithoutRawValue(string? target)
    {
        var formatted = CookieProbeTargetFormatter.Format(target);

        Assert.Equal("Некорректная цель", formatted.Label);
        Assert.Null(formatted.SafeUrl);

        if (!string.IsNullOrEmpty(target))
        {
            Assert.DoesNotContain(target, formatted.Label, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void LongPathLabelIsTruncated()
    {
        var formatted = CookieProbeTargetFormatter.Format(
            "https://music.yandex.ru/" + new string('a', 200)
        );

        Assert.True(formatted.Label.Length <= 100);
        Assert.EndsWith("…", formatted.Label, StringComparison.Ordinal);
    }
}
