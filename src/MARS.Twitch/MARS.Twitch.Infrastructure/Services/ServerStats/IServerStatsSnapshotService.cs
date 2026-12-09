using MARS.Twitch.Application.Models;

namespace MARS.Twitch.Infrastructure.Services.ServerStats;

/// <summary>
/// Снимок статистики сервера и флагов подключений.
/// </summary>
public interface IServerStatsSnapshotService
{
    /// <summary>Последний готовый снимок; <c>null</c>, пока первый расчёт не завершён.</summary>
    ServerStatsResponse? Current { get; }

    /// <summary>
    /// Возвращает готовый снимок, а при его отсутствии строит новый. Ошибка
    /// построения пробрасывается: вызывающий решает, отдать 500/ошибку в
    /// конверте или старые данные.
    /// </summary>
    Task<ServerStatsResponse> GetSnapshotAsync(CancellationToken cancellationToken = default);

    /// <summary>Пересчитывает снимок и сохраняет его.</summary>
    Task<ServerStatsResponse> RefreshAsync(CancellationToken cancellationToken = default);
}
