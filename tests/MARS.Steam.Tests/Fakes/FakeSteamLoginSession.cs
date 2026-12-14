using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;

namespace MARS.Steam.Tests.Fakes;

/// <summary>
/// Сессия входа для тестов контроллера: отвечает заданным исходом или бросает
/// заданное исключение, не ходя в Steam.
/// </summary>
internal sealed class FakeSteamLoginSession : ISteamLoginSession
{
    public SteamLoginStatusDto Result { get; set; } = SteamLoginStatusDto.Pending;

    public Exception? Failure { get; set; }

    /// <summary>Начало QR-входа можно сломать так же, как это делает Steam.</summary>
    public Exception? StartQrFailure { get; set; }

    public SteamCredentialsRequest? LastRequest { get; private set; }

    public Task<SteamQrStartDto> StartQrAsync(CancellationToken cancellationToken = default)
    {
        if (StartQrFailure is not null)
        {
            throw StartQrFailure;
        }

        return Task.FromResult(new SteamQrStartDto("https://example.invalid/qr"));
    }

    public Task<SteamLoginStatusDto> PollQrAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result);

    public Task<SteamLoginStatusDto> LogInAsync(
        SteamCredentialsRequest request,
        CancellationToken cancellationToken = default
    )
    {
        LastRequest = request;

        if (Failure is not null)
        {
            throw Failure;
        }

        return Task.FromResult(Result);
    }
}
