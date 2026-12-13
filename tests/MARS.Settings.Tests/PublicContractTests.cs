using MARS.TestKit;

namespace MARS.Settings.Tests;

/// <summary>
/// Контракт публичной поверхности сборки: каждый публичный тип создаётся, каждое
/// читаемое и записываемое свойство возвращает положенное значение обратно, все
/// статические инициализаторы отрабатывают без исключений.
/// </summary>
public class PublicContractTests
{
    [Fact]
    public void PublicTypesAreConstructibleAndPropertiesRoundTrip()
    {
        var assemblies = new[]
        {
            "MARS.Settings.Domain",
            "MARS.Settings.Application",
            "MARS.Settings.Models",
            // MARS.Settings.Api не входит: контроллер и gRPC-служба наследуют
            // внешние базовые классы, а их действия проверяет ControllerSuite.
            "MARS.Settings.Infrastructure.Postgres",
            "MARS.Settings.Host",
        };

        foreach (var assembly in assemblies)
        {
            var result = PublicContractVerifier.VerifyAssembly(assembly);

            Assert.True(
                result.TypesInspected > 0,
                $"{assembly}: проверка не нашла ни одного публичного типа."
            );
            Assert.True(
                result.Violations.Count == 0,
                $"{assembly}:{Environment.NewLine}{PublicContractVerifier.Describe(result)}"
            );
        }
    }

    /// <summary>
    /// Даты приводятся к UTC на границе с базой: иначе запись
    /// <c>DateTime.Now</c> в <c>timestamp with time zone</c> падает на живом
    /// PostgreSQL.
    /// </summary>
    [Fact]
    public void DatesAreConvertedToUtc()
    {
        Assert.Empty(UtcDatesConventionVerifier.Verify("MARS.Settings.Infrastructure.Postgres"));
    }
}
