using MARS.Steam.Application.Models;

namespace MARS.Steam.Application.Ports;

/// <summary>
/// Обработка одного снимка presence: фильтр, дедупликация, маршрут и отправка.
/// </summary>
/// <remarks>
/// Отдельный порт, а не метод фонового сервиса: решения проверяются юнит-тестами
/// без Steam, БД и gRPC.
/// </remarks>
public interface ISteamPresenceProcessor
{
    Task ProcessAsync(
        IReadOnlyList<Domain.Entities.SteamTarget> targets,
        IReadOnlyList<SteamPresence> presences,
        CancellationToken cancellationToken = default
    );
}
