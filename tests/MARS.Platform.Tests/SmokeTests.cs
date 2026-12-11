using System.Reflection;

namespace MARS.Platform.Tests;

public class SmokeTests
{
    /// <summary>
    /// Без ссылки на Platform.Infrastructure.YouTube тест-проект собирался бы
    /// успешно, проверяя только себя.
    /// </summary>
    [Fact]
    public void ServiceAssemblyIsLoadable()
    {
        var assembly = Assembly.Load("MARS.Platform.Infrastructure.YouTube");

        Assert.Equal("MARS.Platform.Infrastructure.YouTube", assembly.GetName().Name);
    }
}
