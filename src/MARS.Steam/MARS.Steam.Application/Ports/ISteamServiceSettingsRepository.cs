using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Ports;

/// <summary>Единственная строка глобальных настроек сервиса.</summary>
public interface ISteamServiceSettingsRepository
{
    /// <summary>
    /// Возвращает настройки; если строки ещё нет, отдаёт значения по умолчанию
    /// (пересылка приглашений включена).
    /// </summary>
    Task<SteamServiceSettings> GetAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(SteamServiceSettings settings, CancellationToken cancellationToken = default);
}
