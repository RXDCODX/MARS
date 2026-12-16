using System.Runtime.InteropServices;
using MARS.YouTube.Infrastructure.YtDlp.Binaries;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class YtDlpBinaryManagerTests
{
    [Fact]
    public async Task FirstCallBootstrapsVersionedBinaryAndCurrentPointer()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = CreateOptions(directory.Root);
        var downloader = new FakeYtDlpBinaryDownloader();
        var validator = new FakeYtDlpBinaryValidator { Version = "2026.01.01" };
        var manager = CreateManager(options, downloader, validator);

        var executable = await manager.GetExecutablePathAsync(cancellationToken);

        Assert.Equal(options.CurrentBinaryPath, executable);
        Assert.True(File.Exists(executable));
        Assert.Equal("2026.01.01", manager.GetStatus().Version);
        Assert.True(manager.GetStatus().IsReady);
        Assert.Equal(1, downloader.Calls);
        Assert.True(File.Exists(Path.Combine(options.VersionsDirectory, "yt-dlp-2026.01.01")));
        Assert.True(Directory.Exists(options.PluginsDirectory));
    }

    [Fact]
    public async Task UpdateSwapsCurrentPointerAndKeepsOldVersions()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = CreateOptions(directory.Root);
        var downloader = new FakeYtDlpBinaryDownloader { Content = "version-one" };
        var validator = new FakeYtDlpBinaryValidator { Version = "1" };
        var manager = CreateManager(options, downloader, validator);

        await manager.GetExecutablePathAsync(cancellationToken);

        validator.Version = "2";
        downloader.Content = "version-two";

        var outcome = await manager.UpdateAsync(cancellationToken);

        Assert.True(outcome.Updated);
        Assert.Equal("2", outcome.Version);
        Assert.Equal("2", manager.GetStatus().Version);
        Assert.Equal(
            "version-two",
            await File.ReadAllTextAsync(options.CurrentBinaryPath, cancellationToken)
        );
        Assert.Equal(
            "version-two",
            await File.ReadAllTextAsync(
                Path.Combine(options.VersionsDirectory, "yt-dlp-2"),
                cancellationToken
            )
        );
        Assert.True(File.Exists(Path.Combine(options.VersionsDirectory, "yt-dlp-1")));
        Assert.NotNull(manager.GetStatus().LastUpdateCheckUtc);
        Assert.NotNull(manager.GetStatus().LastUpdatedUtc);
    }

    [Fact]
    public async Task SameVersionDoesNotReplaceCurrent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = CreateOptions(directory.Root);
        var downloader = new FakeYtDlpBinaryDownloader();
        var validator = new FakeYtDlpBinaryValidator { Version = "1" };
        var manager = CreateManager(options, downloader, validator);

        await manager.GetExecutablePathAsync(cancellationToken);

        var lastUpdated = manager.GetStatus().LastUpdatedUtc;
        var outcome = await manager.UpdateAsync(cancellationToken);

        Assert.False(outcome.Updated);
        Assert.Equal("1", manager.GetStatus().Version);
        Assert.Equal(lastUpdated, manager.GetStatus().LastUpdatedUtc);
    }

    [Fact]
    public async Task DownloadFailureLeavesCurrentVersionRunning()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = CreateOptions(directory.Root);
        var downloader = new FakeYtDlpBinaryDownloader { Content = "version-one" };
        var validator = new FakeYtDlpBinaryValidator { Version = "1" };
        var manager = CreateManager(options, downloader, validator);

        await manager.GetExecutablePathAsync(cancellationToken);

        var lastUpdated = manager.GetStatus().LastUpdatedUtc;
        downloader.Failure = new HttpRequestException("network is down");

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            manager.UpdateAsync(cancellationToken)
        );

        Assert.Equal("1", manager.GetStatus().Version);
        Assert.True(File.Exists(options.CurrentBinaryPath));
        Assert.Equal(
            "version-one",
            await File.ReadAllTextAsync(options.CurrentBinaryPath, cancellationToken)
        );
        Assert.NotNull(manager.GetStatus().LastUpdateCheckUtc);
        Assert.Equal(lastUpdated, manager.GetStatus().LastUpdatedUtc);
    }

    [Fact]
    public async Task PruningKeepsOnlyThreeVersionsIncludingCurrent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = CreateOptions(directory.Root);
        var downloader = new FakeYtDlpBinaryDownloader();
        var validator = new FakeYtDlpBinaryValidator { Version = "1" };
        var manager = CreateManager(options, downloader, validator);

        await manager.GetExecutablePathAsync(cancellationToken);

        foreach (var version in new[] { "2", "3", "4", "5" })
        {
            validator.Version = version;
            await manager.UpdateAsync(cancellationToken);
        }

        var versions = Directory.GetFiles(options.VersionsDirectory, "yt-dlp-*");

        Assert.Equal(3, versions.Length);
        Assert.Contains(versions, path => Path.GetFileName(path) == "yt-dlp-5");
    }

    [Theory]
    [InlineData("linux", Architecture.X64, "yt-dlp_linux")]
    [InlineData("linux", Architecture.Arm64, "yt-dlp_linux_aarch64")]
    [InlineData("linux", Architecture.Arm, "yt-dlp_linux_armv7l")]
    [InlineData("windows", Architecture.X64, "yt-dlp.exe")]
    [InlineData("windows", Architecture.X86, "yt-dlp_x86.exe")]
    [InlineData("macos", Architecture.Arm64, "yt-dlp_macos")]
    public void ReleaseAssetMatchesOperatingSystemAndArchitecture(
        string platform,
        Architecture architecture,
        string expected
    )
    {
        var os = platform switch
        {
            "windows" => OSPlatform.Windows,
            "macos" => OSPlatform.OSX,
            _ => OSPlatform.Linux,
        };

        Assert.Equal(expected, YtDlpBinaryManager.ResolveAssetName(os, architecture));
    }

    private static YouTubeOptions CreateOptions(string root) =>
        new()
        {
            BinaryDirectory = Path.Combine(root, "yt-dlp"),
            WorkDirectory = Path.Combine(root, "work"),
            UpdateChannel = "stable",
        };

    private static YtDlpBinaryManager CreateManager(
        YouTubeOptions options,
        FakeYtDlpBinaryDownloader downloader,
        FakeYtDlpBinaryValidator validator
    ) =>
        new(
            Options.Create(options),
            downloader,
            validator,
            TimeProvider.System,
            NullLogger<YtDlpBinaryManager>.Instance
        );
}
