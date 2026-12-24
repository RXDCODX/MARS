using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Хранилище результата последней живой проверки cookies.
/// </summary>
public interface ICookieProbeStateStore
{
    Task<IReadOnlyList<CookieProbeState>> GetAllAsync(CancellationToken cancellationToken);

    Task RecordAsync(CookieProbeState state, CancellationToken cancellationToken);
}
