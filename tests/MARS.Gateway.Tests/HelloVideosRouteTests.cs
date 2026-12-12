using System.Text.Json;

namespace MARS.Gateway.Tests;

/// <summary>
/// Маршрут админки hello-video. Без него ClientUi получит страницу SPA вместо
/// ответа MARS.Twitch.
/// </summary>
public class HelloVideosRouteTests
{
    [Fact]
    public void Hello_videos_route_targets_twitch_core()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        Assert.True(File.Exists(path), $"Не найден appsettings.json: {path}");

        using var settings = JsonDocument.Parse(File.ReadAllText(path));
        var routes = settings.RootElement.GetProperty("Yarp").GetProperty("Routes");

        Assert.True(
            routes.TryGetProperty("twitch-core-hello-videos", out var route),
            "Маршрут twitch-core-hello-videos не объявлен: /api/HelloVideos уйдёт в catch-all клиента"
        );

        Assert.Equal("twitch-core", route.GetProperty("ClusterId").GetString());
        Assert.Equal(
            "/api/HelloVideos/{**remainder}",
            route.GetProperty("Match").GetProperty("Path").GetString()
        );
    }
}
