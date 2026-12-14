using MARS.Steam.Application.Models;

namespace MARS.Steam.Application.Ports;

/// <summary>
/// Вход в Steam из UI: QR-код и логин с паролем.
/// </summary>
/// <remarks>
/// Состояние сессии входа живёт в памяти: это короткий диалог, а не данные
/// сервиса. После успеха сохраняется только refresh token.
/// </remarks>
public interface ISteamLoginSession
{
    /// <summary>Начинает вход по QR-коду и отдаёт ссылку, которую рисует UI.</summary>
    Task<SteamQrStartDto> StartQrAsync(CancellationToken cancellationToken = default);

    /// <summary>Один шаг опроса QR-сессии.</summary>
    Task<SteamLoginStatusDto> PollQrAsync(CancellationToken cancellationToken = default);

    /// <summary>Вход по логину и паролю; при требовании кода вернёт <c>guard-required</c>.</summary>
    Task<SteamLoginStatusDto> LogInAsync(
        SteamCredentialsRequest request,
        CancellationToken cancellationToken = default
    );
}
