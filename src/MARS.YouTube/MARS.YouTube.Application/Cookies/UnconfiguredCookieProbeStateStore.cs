using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Хранилище результата живой проверки cookies по умолчанию без БД.
/// </summary>
public sealed class UnconfiguredCookieProbeStateStore : ICookieProbeStateStore
{
    private const string Message = "Хранилище состояния проверки cookies не настроено.";

    public Task<IReadOnlyList<CookieProbeState>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromException<IReadOnlyList<CookieProbeState>>(new InvalidOperationException(Message));

    public Task RecordAsync(CookieProbeState state, CancellationToken cancellationToken) =>
        Task.FromException(new InvalidOperationException(Message));
}
