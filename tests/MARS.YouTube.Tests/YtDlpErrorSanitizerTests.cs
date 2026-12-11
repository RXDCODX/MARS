using MARS.YouTube.Infrastructure.YtDlp;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;

namespace MARS.YouTube.Tests;

public class YtDlpErrorSanitizerTests
{
    private static YouTubeOptions Options() =>
        new()
        {
            CookiesFile = "/run/secrets/youtube-cookies.txt",
            ProxyUrl = "http://user:secret@egress-proxy:7890",
        };

    [Fact]
    public void RemovesCredentialsAndCookiesPath()
    {
        var text = YtDlpErrorSanitizer.Sanitize(
            "ERROR: unable to open /run/secrets/youtube-cookies.txt via http://user:secret@egress-proxy:7890",
            Options()
        );

        Assert.DoesNotContain("youtube-cookies.txt", text);
        Assert.DoesNotContain("secret", text);
        Assert.Contains("<cookies>", text);
        Assert.Contains("<proxy>", text);
    }

    [Fact]
    public void DropsQuerySignatureAndExpiry()
    {
        var text = YtDlpErrorSanitizer.Sanitize(
            "ERROR: HTTP Error 403: Forbidden url https://rr1---sn-abc.googlevideo.com/videoplayback?token=abc&expire=1700000000&sig=xyz failed",
            Options()
        );

        Assert.DoesNotContain("googlevideo", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token=", text, StringComparison.Ordinal);
        Assert.DoesNotContain("expire=", text, StringComparison.Ordinal);
        Assert.DoesNotContain("sig=", text, StringComparison.Ordinal);
        Assert.Contains("HTTP Error 403", text);
    }

    [Fact]
    public void DropsQueryStringOfOrdinaryUrl()
    {
        var text = YtDlpErrorSanitizer.Sanitize(
            "ERROR: retry https://example.test/media?token=abc&expire=42",
            Options()
        );

        Assert.DoesNotContain("token=", text, StringComparison.Ordinal);
        Assert.DoesNotContain("expire=", text, StringComparison.Ordinal);
        Assert.Contains("https://example.test/media", text);
    }
}
