using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Снимок собирается из базы: сервис не держит presence в памяти между тиками,
/// поэтому снимок одинаков для только что подключённого браузера и для REST.
/// </summary>
public sealed class SteamStatusService(
    ISteamAccountRepository accounts,
    ISteamTargetRepository targets,
    ISteamTargetStateFactory states
) : ISteamStatusService
{
    public async Task<SteamSnapshotDto> GetSnapshotAsync(
        CancellationToken cancellationToken = default
    )
    {
        var account = await accounts.GetAsync(cancellationToken);
        var targetStates = await GetTargetStatesAsync(cancellationToken);

        return new SteamSnapshotDto(
            account is null ? null : SteamDtoMapper.ToDto(account),
            targetStates
        );
    }

    public async Task<IReadOnlyList<SteamTargetStateDto>> GetTargetStatesAsync(
        CancellationToken cancellationToken = default
    )
    {
        var enabled = await targets.ListEnabledAsync(cancellationToken);

        return enabled.Select(states.Create).OrderBy(state => state.TargetId).ToList();
    }
}
