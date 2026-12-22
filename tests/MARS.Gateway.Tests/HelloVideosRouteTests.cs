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

    /// <summary>
    /// Ролики hello-video лежат в томе MediaStorage под HelloVideos/ и
    /// раздаются статикой. Без маршрута Gateway отдаёт SPA-заглушку
    /// (text/html), и видео в оверлее падает с video-error.
    /// </summary>
    [Fact]
    public void Hello_videos_media_route_targets_media_storage()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        using var settings = JsonDocument.Parse(File.ReadAllText(path));
        var routes = settings.RootElement.GetProperty("Yarp").GetProperty("Routes");

        Assert.True(
            routes.TryGetProperty("hello-videos-media", out var route),
            "Маршрут hello-videos-media не объявлен: /HelloVideos/* уйдёт в catch-all клиента"
        );

        Assert.Equal("media-storage", route.GetProperty("ClusterId").GetString());
        Assert.Equal(
            "/HelloVideos/{**remainder}",
            route.GetProperty("Match").GetProperty("Path").GetString()
        );
    }
}
