using MARS.YouTube.Application.Ports;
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
        var installer = new StubPluginInstaller();
        var worker = new YtDlpUpdateWorker(
            manager,
            Options.Create(options),
            NullLogger<YtDlpUpdateWorker>.Instance,
            installer
        );

        await worker.StartAsync(cancellationToken);

        for (
            var attempt = 0;
            attempt < 100 && (manager.GetExecutablePathCalls == 0 || installer.Calls == 0);
            attempt++
        )
        {
            await Task.Delay(10, cancellationToken);
        }

        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(1, manager.GetExecutablePathCalls);
        Assert.Equal(1, installer.Calls);
    }

    private sealed class StubPluginInstaller : IYtDlpPluginInstaller
    {
        public int Calls { get; private set; }

        public Task EnsureInstalledAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Шаг периодического обновления не роняет сервис: сеть может быть
    /// недоступна, а текущая версия бинаря остаётся рабочей.
    /// </summary>
    [Fact]
    public async Task UpdateSafelySwallowsManagerFailure()
    {
        using var directory = new TemporaryDirectory();
        var manager = new FakeYtDlpBinaryManager
        {
            UpdateException = new InvalidOperationException("сеть недоступна"),
        };
        var worker = new YtDlpUpdateWorker(
            manager,
            Options.Create(
                new YouTubeOptions { BinaryDirectory = Path.Combine(directory.Root, "yt-dlp") }
            ),
            NullLogger<YtDlpUpdateWorker>.Instance
        );

        await worker.UpdateSafelyAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, manager.UpdateCalls);
    }

    [Fact]
    public async Task UpdateSafelyRunsManagerUpdate()
    {
        using var directory = new TemporaryDirectory();
        var manager = new FakeYtDlpBinaryManager();
        var worker = new YtDlpUpdateWorker(
            manager,
            Options.Create(
                new YouTubeOptions { BinaryDirectory = Path.Combine(directory.Root, "yt-dlp") }
            ),
            NullLogger<YtDlpUpdateWorker>.Instance
        );

        await worker.UpdateSafelyAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, manager.UpdateCalls);
    }
}
