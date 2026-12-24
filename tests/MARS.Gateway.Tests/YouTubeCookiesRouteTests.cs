using System.Text.Json;

namespace MARS.Gateway.Tests;

/// <summary>
/// Узкие маршруты cookies MARS.YouTube: открытые пользовательские эндпоинты
/// userscript и защищённый ServiceApiKey API управления.
/// </summary>
public sealed class YouTubeCookiesRouteTests
{
    private static readonly (string Name, string Path)[] OpenRoutes =
    [
        ("youtube-cookies-sync", "/api/YouTube/cookies/{provider}/sync"),
        ("youtube-cookies-userscript-file", "/api/YouTube/cookies/userscript.user.js"),
        ("youtube-cookies-userscript-runtime", "/api/YouTube/cookies/userscript-runtime"),
        ("youtube-cookies-client-log", "/api/YouTube/cookies/userscript/client-log"),
        ("youtube-cookies-heartbeat", "/api/YouTube/cookies/userscript/heartbeat"),
    ];

    [Fact]
    public void CookiesRoutesAreNarrowAuthenticatedAndTargetYouTubeCluster()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        Assert.True(File.Exists(path), $"Не найден appsettings.json: {path}");

        using var settings = JsonDocument.Parse(File.ReadAllText(path));
        var yarp = settings.RootElement.GetProperty("Yarp");
        var routes = yarp.GetProperty("Routes");

        var exact = routes.GetProperty("youtube-cookies");
        var subpaths = routes.GetProperty("youtube-cookies-subpaths");

        Assert.Equal("youtube", exact.GetProperty("ClusterId").GetString());
        Assert.Equal("youtube", subpaths.GetProperty("ClusterId").GetString());
        Assert.Equal(
            "/api/YouTube/cookies",
            exact.GetProperty("Match").GetProperty("Path").GetString()
        );
        Assert.Equal(
            "/api/YouTube/cookies/{**remainder}",
            subpaths.GetProperty("Match").GetProperty("Path").GetString()
        );
        Assert.Equal("ServiceApiKey", exact.GetProperty("AuthorizationPolicy").GetString());
        Assert.Equal("ServiceApiKey", subpaths.GetProperty("AuthorizationPolicy").GetString());

        var protectedOrder = subpaths.TryGetProperty("Order", out var orderElement)
            ? orderElement.GetInt32()
            : 0;

        foreach (var (name, expectedPath) in OpenRoutes)
        {
            Assert.True(routes.TryGetProperty(name, out var open), $"Нет маршрута {name}.");
            Assert.Equal("youtube", open.GetProperty("ClusterId").GetString());
            Assert.Equal(expectedPath, open.GetProperty("Match").GetProperty("Path").GetString());
            Assert.False(
                open.TryGetProperty("AuthorizationPolicy", out _),
                $"Открытый маршрут {name} не должен требовать ServiceApiKey."
            );
            Assert.True(
                open.TryGetProperty("Order", out var openOrder)
                    && openOrder.GetInt32() < protectedOrder,
                $"Открытый маршрут {name} должен иметь приоритет выше защищённого catch-all."
            );
        }

        var cluster = yarp.GetProperty("Clusters").GetProperty("youtube");
        Assert.Equal(
            "http://youtube:8080/",
            cluster
                .GetProperty("Destinations")
                .GetProperty("destination1")
                .GetProperty("Address")
                .GetString()
        );

        foreach (var route in routes.EnumerateObject())
        {
            var routePath = route.Value.GetProperty("Match").GetProperty("Path").GetString();
            Assert.NotEqual("/api/YouTube/{**remainder}", routePath);
            Assert.NotEqual("/api/YouTube", routePath);
        }
    }
}
