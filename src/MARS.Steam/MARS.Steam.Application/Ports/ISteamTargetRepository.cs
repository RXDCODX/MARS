using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Ports;

/// <summary>
/// Цели вместе с их стримером: фоновая обработка читает их пачкой, а не по
/// одной.
/// </summary>
public interface ISteamTargetRepository
{
    /// <summary>
    /// Включённые цели включённых стримеров с заполненной навигацией
    /// <see cref="SteamTarget.Streamer"/>.
    /// </summary>
    Task<IReadOnlyList<SteamTarget>> ListEnabledAsync(
        CancellationToken cancellationToken = default
    );

    Task<SteamTarget?> GetAsync(long id, CancellationToken cancellationToken = default);

    Task<SteamTarget> AddAsync(SteamTarget target, CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(SteamTarget target, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default);
}
