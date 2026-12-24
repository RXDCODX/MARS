using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class RecordingCookieProbeTargetRecorder : ICookieProbeTargetRecorder
{
    public List<(CookieProvider Provider, string? Target)> Records { get; } = [];

    public bool Throw { get; set; }

    public Task RecordFailureAsync(
        CookieProvider provider,
        string? target,
        CancellationToken cancellationToken
    )
    {
        Records.Add((provider, target));

        if (Throw)
        {
            throw new InvalidOperationException("recorder down");
        }

        return Task.CompletedTask;
    }
}
