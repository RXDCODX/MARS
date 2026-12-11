using MARS.YouTube.Infrastructure.YtDlp.Binaries;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using MARS.YouTube.Tests.Fakes;

namespace MARS.YouTube.Tests;

public class ProcessYtDlpBinaryValidatorTests
{
    [Fact]
    public async Task ReturnsVersionFromStdout()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, "2026.01.01\n", string.Empty, false),
        };
        var validator = new ProcessYtDlpBinaryValidator(executor);

        var version = await validator.GetVersionAsync("/app/yt-dlp/current", cancellationToken);

        Assert.Equal("2026.01.01", version);
        Assert.Equal("--version", Assert.Single(executor.LastArguments));
    }

    [Fact]
    public async Task NonZeroExitReturnsNull()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(1, "garbage", "error", false),
        };
        var validator = new ProcessYtDlpBinaryValidator(executor);

        Assert.Null(await validator.GetVersionAsync("/app/yt-dlp/current", cancellationToken));
    }

    [Fact]
    public async Task TimeoutReturnsNull()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(-1, string.Empty, string.Empty, true),
        };
        var validator = new ProcessYtDlpBinaryValidator(executor);

        Assert.Null(await validator.GetVersionAsync("/app/yt-dlp/current", cancellationToken));
    }

    [Fact]
    public async Task EmptyOutputReturnsNull()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, "  ", string.Empty, false),
        };
        var validator = new ProcessYtDlpBinaryValidator(executor);

        Assert.Null(await validator.GetVersionAsync("/app/yt-dlp/current", cancellationToken));
    }
}
