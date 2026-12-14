using MARS.Steam.Infrastructure.Steam;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MARS.Steam.Infrastructure.Health;

/// <summary>
/// Health сервиса: ошибка входа в Steam — degraded, а не unhealthy.
/// </summary>
/// <remarks>
/// Неверный или отозванный токен чинится из UI, и REST с хабом при этом должны
/// остаться доступны: Unhealthy вывел бы контейнер из строя и закрыл бы ровно
/// тот экран, где токен меняют.
/// </remarks>
public sealed class SteamHealthCheck(SteamConnectionState state) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        var error = state.LastError;

        if (!string.IsNullOrEmpty(error))
        {
            return Task.FromResult(
                HealthCheckResult.Degraded(
                    "Вход в Steam не выполнен.",
                    data: new Dictionary<string, object> { ["error"] = error }
                )
            );
        }

        return Task.FromResult(
            state.Connected
                ? HealthCheckResult.Healthy("Steam подключён.")
                : HealthCheckResult.Degraded("Steam ещё не подключён.")
        );
    }
}
