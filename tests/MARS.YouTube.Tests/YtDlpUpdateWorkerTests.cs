using MARS.YouTube.Infrastructure.YtDlp;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class YtDlpUpdateWorkerTests
{
    [Fact]
    public async Task BootstrapRunsAtStartupAndWorkerStopsCleanly()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions
        {
            BinaryDirectory = Path.Combine(directory.Root, "yt-dlp"),
            WorkDirectory = Path.Combine(directory.Root, "work"),
            PoTokenProviderUrl = "http://bgutil:4416",
        };
        var manager = new FakeYtDlpBinaryManager();
        var worker = new YtDlpUpdateWorker(
            manager,
            Options.Create(options),
            NullLogger<YtDlpUpdateWorker>.Instance
        );

        await worker.StartAsync(cancellationToken);

        for (var attempt = 0; attempt < 100 && manager.GetExecutablePathCalls == 0; attempt++)
        {
            await Task.Delay(10, cancellationToken);
        }

        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(1, manager.GetExecutablePathCalls);
    }
}
