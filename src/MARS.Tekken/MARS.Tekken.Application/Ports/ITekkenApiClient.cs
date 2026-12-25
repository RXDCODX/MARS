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
    /// Ранг и очки конкретного персонажа из лидерборда друзей (opcode 2700,
    /// <c>friendFlag=true</c>). Игрок должен быть в друзьях у аккаунта
    /// Cosmos-сессии, иначе возвращается <c>null</c>.
    /// </summary>
    Task<TekkenCharacterRank?> GetFriendCharacterRankAsync(
        string pUserId,
        string polarisId,
        string charaId,
        CancellationToken cancellationToken = default
    );
}
