using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Живая проверка cookies реальным yt-dlp без скачивания медиа.
/// </summary>
public interface ICookieLiveProbe
{
    Task<CookieProbeResult> ProbeAsync(
        CookieProvider provider,
        string netscapeCookies,
        CancellationToken cancellationToken
    );
}
