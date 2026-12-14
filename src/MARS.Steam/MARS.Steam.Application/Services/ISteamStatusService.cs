using MARS.Steam.Application.Models;

namespace MARS.Steam.Application.Services;

/// <summary>Снимок состояния для хаба и <c>GET state</c>.</summary>
public interface ISteamStatusService
{
    Task<SteamSnapshotDto> GetSnapshotAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SteamTargetStateDto>> GetTargetStatesAsync(
        CancellationToken cancellationToken = default
    );
}
