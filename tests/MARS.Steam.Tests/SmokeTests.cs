using System.Reflection;
using MARS.TestKit;

namespace MARS.Steam.Tests;

public class SmokeTests
{
    /// <summary>
    /// Сборка сервиса реально попала в выходную папку тестов: без ссылки на
    /// проект пустой тест-проект собирался бы успешно, но проверять было бы нечего.
    /// </summary>
    [Fact]
    public void ServiceAssemblyIsLoadable()
    {
        var assembly = Assembly.Load("MARS.Steam.Host");

        Assert.Equal("MARS.Steam.Host", assembly.GetName().Name);
    }

    /// <summary>
    /// Фабрика контекста для <c>dotnet ef</c> собирается: иначе поломка
    /// всплывала бы у разработчика на scaffold-миграции, а не в CI.
    /// </summary>
    [Fact]
    public void DesignTimeFactoryBuildsRelationalContext()
    {
        var failures = DesignTimeFactoryVerifier.Verify("MARS.Steam.Infrastructure.Postgres");

        Assert.Empty(failures);
    }
}
