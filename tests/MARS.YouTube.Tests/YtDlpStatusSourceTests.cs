using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class YtDlpStatusSourceTests
{
    [Fact]
    public void ExposesBinaryStateAndProxyFlag()
    {
        var options = new YouTubeOptions
        {
            ProxyUrl = "http://egress-proxy:7890",
            UpdateChannel = "stable",
        };
        var source = new YtDlpStatusSource(new FakeYtDlpBinaryManager(), Options.Create(options));

        var status = source.GetStatus();

        Assert.Equal("2026.01.01", status.YtDlpVersion);
        Assert.Equal("stable", status.UpdateChannel);
        Assert.True(status.ProxyConfigured);
    }

    [Fact]
    public void ExposesCookiesDiagnostics()
    {
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions
        {
            BinaryDirectory = directory.Root,
            CookiesFile = "/run/secrets/youtube-cookies.txt",
        };
        var source = new YtDlpStatusSource(new FakeYtDlpBinaryManager(), Options.Create(options));

        var status = source.GetStatus();

        Assert.True(status.CookiesConfigured);
    }
}
