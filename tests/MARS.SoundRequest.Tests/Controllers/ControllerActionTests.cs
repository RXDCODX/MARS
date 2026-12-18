using MARS.TestKit;

namespace MARS.SoundRequest.Tests.Controllers;

/// <summary>
/// Все действия контроллеров сервиса вызываются с подставляемыми аргументами и
/// обязаны вернуть результат, а не упасть. Настоящие условия проверяют точечные
/// тесты; этот обход ловит то, что ломается молча: забытый аргумент
/// конструктора, значение, на котором действие падает, опечатку в маршруте.
/// </summary>
public class ControllerActionTests
{
    [Fact]
    public void EveryActionAnswers()
    {
        var report = ControllerSuite.Verify("MARS.SoundRequest.Api");

        Assert.True(report.Failures.Count == 0, report.Describe());
        // SoundRequestController проверяется точечными тестами выше; после
        // удаления SpotifyAuthController других действий у сервиса нет.
    }
}
