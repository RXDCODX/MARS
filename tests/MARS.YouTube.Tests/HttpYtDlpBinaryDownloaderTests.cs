using System.Net;
using MARS.YouTube.Infrastructure.YtDlp.Binaries;

namespace MARS.YouTube.Tests;

public class HttpYtDlpBinaryDownloaderTests
{
    [Fact]
    public async Task DownloadsReleasePayloadToDestination()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var factory = new Fakes.FakeHttpClientFactory(HttpStatusCode.OK, "binary-bytes");
        var downloader = new HttpYtDlpBinaryDownloader(factory);
        var destination = Path.Combine(directory.Root, "versions", "incoming");

        await downloader.DownloadAsync(
            new Uri("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_linux"),
            destination,
            cancellationToken
        );

        Assert.True(File.Exists(destination));
        Assert.Equal("binary-bytes", await File.ReadAllTextAsync(destination, cancellationToken));
    }

    [Fact]
    public async Task HttpErrorIsPropagated()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var factory = new Fakes.FakeHttpClientFactory(HttpStatusCode.NotFound, "missing");
        var downloader = new HttpYtDlpBinaryDownloader(factory);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            downloader.DownloadAsync(
                new Uri("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_linux"),
                Path.Combine(directory.Root, "incoming"),
                cancellationToken
            )
        );
    }
}
