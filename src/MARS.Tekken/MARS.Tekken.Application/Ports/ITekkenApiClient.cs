using MARS.Tekken.Application.Models;

namespace MARS.Tekken.Application.Ports;

public interface ITekkenApiClient
{
    /// <summary>
    /// Резолвит Tekken ID (<c>polarisId</c>) в числовой <c>userId</c>: опкод 601
    /// принимает только его.
    /// </summary>
    Task<string> ResolveUserIdAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    );

    Task<TekkenProfile> GetProfileAsync(
        string userId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<TekkenBattleRecord>> GetRankedHistoryAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Своя сводка владельца сессии (opcode 100) с рангами и очками всех
    /// персонажей. Для чужого игрока API возвращает сводку владельца сессии.
    /// </summary>
    Task<TekkenOwnSummary> GetOwnSummaryAsync(
        string pUserId,
        CancellationToken cancellationToken = default
    );
}
