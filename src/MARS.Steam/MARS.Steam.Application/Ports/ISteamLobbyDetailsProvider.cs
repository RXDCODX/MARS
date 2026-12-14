using MARS.Steam.Application.Models;

namespace MARS.Steam.Application.Ports;

/// <summary>
/// Данные лобби лучшим усилием, отдельно от соединения.
/// </summary>
public interface ISteamLobbyDetailsProvider
{
    Task<SteamLobbyDetails?> GetAsync(
        int appId,
        string lobbyId,
        CancellationToken cancellationToken = default
    );
}
