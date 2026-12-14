using MARS.Steam.Infrastructure.Health;
using MARS.Steam.Infrastructure.Steam;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MARS.Steam.Tests;

/// <summary>
/// Health сервиса: ошибка входа — degraded, а не unhealthy, иначе контейнер
/// выпал бы из строя вместе с экраном, где меняют токен.
/// </summary>
public sealed class SteamHealthCheckTests
{
    [Fact]
    public async Task ErrorIsDegraded()
    {
        var state = new SteamConnectionState();
        state.ReportFailure("Токен отозван");

        var result = await CheckAsync(state);

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Equal("Токен отозван", result.Data["error"]);
    }

    [Fact]
    public async Task ConnectedIsHealthy()
    {
        var state = new SteamConnectionState();
        state.ReportLoggedOn();

        var result = await CheckAsync(state);

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task NeverConnectedIsDegraded()
    {
        var result = await CheckAsync(new SteamConnectionState());

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Contains(
            "не подключён",
            result.Description ?? string.Empty,
            StringComparison.Ordinal
        );
    }

    private static Task<HealthCheckResult> CheckAsync(SteamConnectionState state)
    {
        var check = new SteamHealthCheck(state);

        return check.CheckHealthAsync(
            new HealthCheckContext
            {
                Registration = new HealthCheckRegistration(
                    "steam",
                    check,
                    HealthStatus.Unhealthy,
                    null
                ),
            },
            TestContext.Current.CancellationToken
        );
    }
}
