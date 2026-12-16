using MARS.Tekken.Application.Models;

namespace MARS.Tekken.Application.Ports;

public interface ITekkenApiClient
{
    Task<TekkenProfile> GetProfileAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<TekkenBattleRecord>> GetRankedHistoryAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    );
}
