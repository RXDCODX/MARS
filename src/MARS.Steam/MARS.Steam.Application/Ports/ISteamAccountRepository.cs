using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Ports;

/// <summary>
/// Учётная запись Steam: всегда одна строка, поэтому у репозитория нет
/// идентификатора в сигнатурах.
/// </summary>
public interface ISteamAccountRepository
{
    Task<SteamAccount?> GetAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(SteamAccount account, CancellationToken cancellationToken = default);

    Task DeleteAsync(CancellationToken cancellationToken = default);
}
