using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Best-effort запоминает canary-цель при ошибке cookies, если у провайдера
/// есть активные cookies.
/// </summary>
public interface ICookieProbeTargetRecorder
{
    Task RecordFailureAsync(
        CookieProvider provider,
        string? target,
        CancellationToken cancellationToken
    );
}
