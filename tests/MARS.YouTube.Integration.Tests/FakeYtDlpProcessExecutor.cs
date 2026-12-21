using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.YtDlp.Processes;

namespace MARS.YouTube.Integration.Tests;

internal sealed class FakeYtDlpProcessExecutor : IYtDlpProcessExecutor
{
    private readonly Lock _lock = new();
    private CookieProbeOutcome _probeOutcome = CookieProbeOutcome.Verified;

    public void SetProbeOutcome(CookieProbeOutcome outcome)
    {
        lock (_lock)
        {
            _probeOutcome = outcome;
        }
    }

    public Task<YtDlpProcessResult> ExecuteAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken
    )
    {
        if (arguments.Contains("--version", StringComparer.Ordinal))
        {
            return Task.FromResult(new YtDlpProcessResult(0, "2026.01.01\n", string.Empty, false));
        }

        CookieProbeOutcome outcome;
        lock (_lock)
        {
            outcome = _probeOutcome;
        }

        return Task.FromResult(
            outcome switch
            {
                CookieProbeOutcome.Verified => new YtDlpProcessResult(
                    0,
                    """{ "id": "dQw4w9WgXcQ", "title": "Reference", "formats": [] }""",
                    string.Empty,
                    false
                ),
                CookieProbeOutcome.Rejected => new YtDlpProcessResult(
                    1,
                    string.Empty,
                    "ERROR: Sign in to confirm you're not a bot",
                    false
                ),
                _ => new YtDlpProcessResult(-1, string.Empty, string.Empty, true),
            }
        );
    }
}
