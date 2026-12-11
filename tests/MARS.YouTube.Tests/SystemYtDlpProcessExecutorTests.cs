using MARS.YouTube.Infrastructure.YtDlp.Processes;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class SystemYtDlpProcessExecutorTests
{
    [Fact]
    public async Task CapturesStdoutAndExitCode()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new SystemYtDlpProcessExecutor(
            NullLogger<SystemYtDlpProcessExecutor>.Instance
        );
        var (fileName, arguments) = OperatingSystem.IsWindows()
            ? ("cmd.exe", (IReadOnlyList<string>)["/c", "echo hello"])
            : ("/bin/sh", (IReadOnlyList<string>)["-c", "echo hello"]);

        var result = await executor.ExecuteAsync(
            fileName,
            arguments,
            TimeSpan.FromSeconds(30),
            cancellationToken
        );

        Assert.False(result.TimedOut);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("hello", result.StandardOutput, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReturnsNonZeroExitCode()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new SystemYtDlpProcessExecutor(
            NullLogger<SystemYtDlpProcessExecutor>.Instance
        );
        var (fileName, arguments) = OperatingSystem.IsWindows()
            ? ("cmd.exe", (IReadOnlyList<string>)["/c", "exit 3"])
            : ("/bin/sh", (IReadOnlyList<string>)["-c", "exit 3"]);

        var result = await executor.ExecuteAsync(
            fileName,
            arguments,
            TimeSpan.FromSeconds(30),
            cancellationToken
        );

        Assert.False(result.TimedOut);
        Assert.Equal(3, result.ExitCode);
    }

    [Fact]
    public async Task TimeoutKillsProcessAndReportsTimedOut()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new SystemYtDlpProcessExecutor(
            NullLogger<SystemYtDlpProcessExecutor>.Instance
        );
        var (fileName, arguments) = OperatingSystem.IsWindows()
            ? ("cmd.exe", (IReadOnlyList<string>)["/c", "ping -n 10 127.0.0.1 > nul"])
            : ("/bin/sh", (IReadOnlyList<string>)["-c", "sleep 10"]);

        var result = await executor.ExecuteAsync(
            fileName,
            arguments,
            TimeSpan.FromMilliseconds(100),
            cancellationToken
        );

        Assert.True(result.TimedOut);
        Assert.Equal(-1, result.ExitCode);
    }
}
