using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class FakeYtDlpBinaryManager : IYtDlpBinaryManager
{
    public string ExecutablePath { get; set; } = "/fake/yt-dlp";

    public int GetExecutablePathCalls { get; private set; }

    public int UpdateCalls { get; private set; }

    public Exception? UpdateException { get; set; }

    public YtDlpBinaryStatus GetStatus() => new("2026.01.01", "stable", null, null, true);

    public Task<string> GetExecutablePathAsync(CancellationToken cancellationToken)
    {
        GetExecutablePathCalls++;

        return Task.FromResult(ExecutablePath);
    }

    public Task<YtDlpUpdateOutcome> UpdateAsync(CancellationToken cancellationToken)
    {
        UpdateCalls++;

        if (UpdateException is not null)
        {
            throw UpdateException;
        }

        return Task.FromResult(new YtDlpUpdateOutcome(false, "2026.01.01"));
    }
}
