namespace MARS.YouTube.Application.Ports;

using MARS.YouTube.Application.Cookies;

/// <summary>
/// Best-effort запись события cookies: ошибки хранилища не ломают вызывающую операцию.
/// </summary>
public interface ICookieEventRecorder
{
    Task RecordAsync(CookieEventEntry entry, CancellationToken cancellationToken);
}
