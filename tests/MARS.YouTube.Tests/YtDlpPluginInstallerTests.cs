using System.Net;
using MARS.YouTube.Infrastructure.YtDlp.Binaries;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class YtDlpPluginInstallerTests
{
    [Fact]
    public async Task DownloadsPluginArchiveOnce()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions { BinaryDirectory = directory.Root };
        using var factory = new FakeHttpClientFactory(HttpStatusCode.OK, "zip-bytes");
        var installer = new YtDlpPluginInstaller(
            factory,
            Options.Create(options),
            NullLogger<YtDlpPluginInstaller>.Instance
        );

        await installer.EnsureInstalledAsync(cancellationToken);

        var target = Path.Combine(options.PluginsDirectory, "bgutil-ytdlp-pot-provider.zip");
        Assert.Equal("zip-bytes", await File.ReadAllTextAsync(target, cancellationToken));

        File.Delete(target);
        Directory.CreateDirectory(options.PluginsDirectory);
        await File.WriteAllTextAsync(target, "existing", cancellationToken);
        await installer.EnsureInstalledAsync(cancellationToken);

        Assert.Equal("existing", await File.ReadAllTextAsync(target, cancellationToken));
    }

    [Fact]
    public async Task SkipsInstallWhenUrlIsEmpty()
    {
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions
        {
            BinaryDirectory = directory.Root,
            PoTokenPluginUrl = string.Empty,
            YandexMusicPluginUrl = string.Empty,
        };
        using var factory = new FakeHttpClientFactory(HttpStatusCode.OK, "zip-bytes");
        var installer = new YtDlpPluginInstaller(
            factory,
            Options.Create(options),
            NullLogger<YtDlpPluginInstaller>.Instance
        );

        await installer.EnsureInstalledAsync(TestContext.Current.CancellationToken);

        Assert.False(Directory.Exists(options.PluginsDirectory));
    }

    [Fact]
    public async Task DownloadsYandexMusicPluginAndSkipsExistingFile()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions { BinaryDirectory = directory.Root };
        using var factory = new FakeHttpClientFactory(HttpStatusCode.OK, "wheel-bytes");
        var installer = new YtDlpPluginInstaller(
            factory,
            Options.Create(options),
            NullLogger<YtDlpPluginInstaller>.Instance
        );

        await installer.EnsureInstalledAsync(cancellationToken);

        var target = Path.Combine(options.PluginsDirectory, "yt-dlp-yandex-music.whl");
        Assert.Equal("wheel-bytes", await File.ReadAllTextAsync(target, cancellationToken));

        await File.WriteAllTextAsync(target, "existing", cancellationToken);
        await installer.EnsureInstalledAsync(cancellationToken);

        Assert.Equal("existing", await File.ReadAllTextAsync(target, cancellationToken));
    }

    [Fact]
    public async Task InstallsYandexMusicPluginWhenPoTokenUrlIsEmpty()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions
        {
            BinaryDirectory = directory.Root,
            PoTokenPluginUrl = string.Empty,
        };
        using var factory = new FakeHttpClientFactory(HttpStatusCode.OK, "wheel-bytes");
        var installer = new YtDlpPluginInstaller(
            factory,
            Options.Create(options),
            NullLogger<YtDlpPluginInstaller>.Instance
        );

        await installer.EnsureInstalledAsync(cancellationToken);

        Assert.Equal(
            "wheel-bytes",
            await File.ReadAllTextAsync(
                Path.Combine(options.PluginsDirectory, "yt-dlp-yandex-music.whl"),
                cancellationToken
            )
        );
        Assert.False(
            File.Exists(Path.Combine(options.PluginsDirectory, "bgutil-ytdlp-pot-provider.zip"))
        );
    }

    [Fact]
    public async Task FailedPluginDownloadIsSkippedWithoutThrowing()
    {
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions
        {
            BinaryDirectory = directory.Root,
            PoTokenPluginUrl = string.Empty,
        };
        using var factory = new FakeHttpClientFactory(HttpStatusCode.InternalServerError, "error");
        var installer = new YtDlpPluginInstaller(
            factory,
            Options.Create(options),
            NullLogger<YtDlpPluginInstaller>.Instance
        );

        await installer.EnsureInstalledAsync(TestContext.Current.CancellationToken);

        Assert.Empty(Directory.EnumerateFiles(options.PluginsDirectory));
    }
}
