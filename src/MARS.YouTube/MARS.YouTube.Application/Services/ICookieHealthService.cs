using MARS.Shared.Contracts.YouTube.Rest;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Собирает сводное здоровье cookies для панели управления.
/// </summary>
public interface ICookieHealthService
{
    Task<CookieHealthDto> GetHealthAsync(CancellationToken cancellationToken);
}
