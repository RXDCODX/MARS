namespace MARS.Settings.Tests;

/// <summary>Дым: сборка сервиса действительно загружается из тест-проекта.</summary>
public class SmokeTests
{
    [Fact]
    public void HostAssemblyLoads()
    {
        Assert.NotNull(typeof(MARS.Settings.Host.Program).Assembly);
    }

    [Fact]
    public void ApiAssemblyLoads()
    {
        Assert.NotNull(typeof(MARS.Settings.Api.Controllers.LinkRulesController).Assembly);
    }
}
