using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class StubCookieLiveProbe : MARS.YouTube.Application.Ports.ICookieLiveProbe
{
    public CookieProbeResult Result { get; set; } =
        new(CookieProbeOutcome.Verified, "Cookies проверены через yt-dlp.");

    public List<(CookieProvider Provider, string Jar)> Calls { get; } = [];

    public Task<CookieProbeResult> ProbeAsync(
        CookieProvider provider,
        string netscapeCookies,
        CancellationToken cancellationToken
    )
    {
        Calls.Add((provider, netscapeCookies));

        return Task.FromResult(Result);
    }
}
