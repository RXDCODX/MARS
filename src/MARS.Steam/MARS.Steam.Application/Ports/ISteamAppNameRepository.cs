using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Ports;

/// <summary>Кэш имён игр в базе.</summary>
public interface ISteamAppNameRepository
{
    Task<SteamAppName?> GetAsync(int appId, CancellationToken cancellationToken = default);

    Task SaveAsync(SteamAppName appName, CancellationToken cancellationToken = default);
}
