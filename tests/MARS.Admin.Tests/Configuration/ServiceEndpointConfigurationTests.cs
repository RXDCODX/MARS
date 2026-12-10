using System.Text.Json;

namespace MARS.Admin.Tests.Configuration;

/// <summary>
/// Конфигурация health-probe'ов админки. Внутри compose сервисы видят друг
/// друга по именам Docker, а не по localhost: если Development-файл переопределит
/// <c>ServiceEndpoints</c> хостовыми портами, панель покажет почти все сервисы
/// остановленными при живых контейнерах. Локальные адреса живут только в
/// профиле запуска IDE.
/// </summary>
public class ServiceEndpointConfigurationTests
{
    [Fact]
    public void BaseSettingsTargetDockerServiceNames()
    {
        var endpoints = LoadEndpoints("admin.appsettings.json");

        Assert.Equal(14, endpoints.Count);
        Assert.All(
            endpoints,
            endpoint =>
            {
                Assert.StartsWith("http://", endpoint.Value, StringComparison.Ordinal);
                Assert.DoesNotContain("localhost", endpoint.Value, StringComparison.Ordinal);
                Assert.DoesNotContain("127.0.0.1", endpoint.Value, StringComparison.Ordinal);
            }
        );
    }

    [Fact]
    public void DevelopmentSettingsDoNotOverrideInternalServiceEndpoints()
    {
        var settings = Load("admin.appsettings.Development.json");

        Assert.False(
            settings.RootElement.TryGetProperty("ServiceEndpoints", out _),
            "appsettings.Development.json не должен задавать ServiceEndpoints: "
                + "контейнеры тоже работают с ASPNETCORE_ENVIRONMENT=Development и "
                + "должны обращаться к сервисам по именам Docker. Для запуска из IDE "
                + "используйте ServiceEndpoints__* в launchSettings.json."
        );
    }

    /// <summary>
    /// Удаление блока из Development-файла не должно ломать отладку с хоста:
    /// все адреса обязаны остаться в профиле <c>MARS.Local</c>.
    /// </summary>
    [Fact]
    public void HostRunProfileKeepsLocalEndpoints()
    {
        var baseEndpoints = LoadEndpoints("admin.appsettings.json");
        var launchSettings = Load("admin.launchSettings.json");
        var profile = launchSettings
            .RootElement.GetProperty("profiles")
            .GetProperty("MARS.Local")
            .GetProperty("environmentVariables");

        foreach (var name in baseEndpoints.Keys)
        {
            var variable = $"ServiceEndpoints__{name}";
            Assert.True(
                profile.TryGetProperty(variable, out var value),
                $"В профиле MARS.Local нет {variable}"
            );
            Assert.Contains("localhost", value.GetString(), StringComparison.Ordinal);
        }
    }

    private static Dictionary<string, string> LoadEndpoints(string fileName)
    {
        var settings = Load(fileName);
        var endpoints = settings.RootElement.GetProperty("ServiceEndpoints");

        return endpoints
            .EnumerateObject()
            .ToDictionary(
                property => property.Name,
                property => property.Value.GetString() ?? string.Empty,
                StringComparer.Ordinal
            );
    }

    private static JsonDocument Load(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, fileName);

        Assert.True(File.Exists(path), $"Не найден конфигурационный файл: {path}");

        return JsonDocument.Parse(File.ReadAllText(path));
    }
}
