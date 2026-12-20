using System.Text.Json;

namespace MARS.Gateway.Tests;

/// <summary>
/// Узкий маршрут управления cookies MARS.YouTube: только /api/YouTube/cookies
/// и его подпути, с обязательным ServiceApiKey.
/// </summary>
public sealed class YouTubeCookiesRouteTests
{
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
