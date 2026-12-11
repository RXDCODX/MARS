using MARS.YouTube.Application;
using MARS.YouTube.Infrastructure.YtDlp.Processes;

namespace MARS.YouTube.Infrastructure.YtDlp.Binaries;

/// <summary>
/// Проверяет бинарь реальным запуском <c>--version</c>.
/// </summary>
public sealed class ProcessYtDlpBinaryValidator(IYtDlpProcessExecutor processExecutor)
    : IYtDlpBinaryValidator
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(30);

    public async Task<string?> GetVersionAsync(
        string binaryPath,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await processExecutor.ExecuteAsync(
                binaryPath,
                ["--version"],
                ProbeTimeout,
                cancellationToken
            );

            if (result.TimedOut || result.ExitCode != 0)
            {
                return null;
            }

            var version = result.StandardOutput.Trim();

            return string.IsNullOrWhiteSpace(version) ? null : version;
        }
        catch (YtDlpException)
        {
            return null;
        }
    }
}
