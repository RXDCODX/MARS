using System.Reflection;

namespace MARS.YouTube.Tests;

public class SmokeTests
{
    /// <summary>
    /// Без ссылки на Host тест-проект собирался бы успешно, проверяя только себя.
    /// </summary>
    [Fact]
    public void ServiceAssemblyIsLoadable()
    {
        var assembly = Assembly.Load("MARS.YouTube");

        Assert.Equal("MARS.YouTube", assembly.GetName().Name);
    }
}
