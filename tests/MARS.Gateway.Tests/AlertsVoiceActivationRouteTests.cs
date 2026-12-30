using System.Text.Json;

namespace MARS.Gateway.Tests;

/// <summary>
/// Маршрут API настроек и подтверждённой речи голосовой активации алертов.
/// </summary>
public sealed class AlertsVoiceActivationRouteTests
{
    [Fact]
    public void Alerts_api_route_targets_alerts_cluster()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        Assert.True(File.Exists(path), $"Не найден appsettings.json: {path}");

        using var settings = JsonDocument.Parse(File.ReadAllText(path));
        var yarp = settings.RootElement.GetProperty("Yarp");
        var routes = yarp.GetProperty("Routes");

        Assert.True(
            routes.TryGetProperty("alerts-api", out var route),
            "Маршрут alerts-api не объявлен: /api/Alerts/voice-activation и /api/Alerts/speech уйдут в SPA"
        );
        Assert.Equal("alerts", route.GetProperty("ClusterId").GetString());
        Assert.Equal(
            "/api/Alerts/{**remainder}",
            route.GetProperty("Match").GetProperty("Path").GetString()
        );

        var cluster = yarp.GetProperty("Clusters").GetProperty("alerts");
        Assert.Equal(
            "http://alerts:8080/",
            cluster
                .GetProperty("Destinations")
                .GetProperty("destination1")
                .GetProperty("Address")
                .GetString()
        );
    }
}
