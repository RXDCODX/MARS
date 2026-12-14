namespace MARS.Steam.Application.Ports;

/// <summary>
/// Справочник имён игр: ленивый резолв через публичный каталог Steam и кэш в базе.
/// </summary>
public interface ISteamAppNameResolver
{
    /// <summary>Имя игры либо <c>null</c>, если справочник не ответил.</summary>
    Task<string?> ResolveAsync(int appId, CancellationToken cancellationToken = default);
}
