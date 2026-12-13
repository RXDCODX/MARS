using MARS.TestKit;

namespace MARS.Settings.Tests.Controllers;

/// <summary>
/// Все действия контроллера вызываются с подставляемыми аргументами и обязаны
/// вернуть результат, а не упасть: обход ловит забытый аргумент конструктора и
/// действие, падающее на значении по умолчанию.
/// </summary>
public class ControllerActionTests
{
    [Fact]
    public void EveryActionAnswers()
    {
        var report = ControllerSuite.Verify("MARS.Settings.Api");

        Assert.True(report.Failures.Count == 0, report.Describe());
        Assert.True(
            report.ActionsInvoked > 0,
            "Ни одного действия не вызвано: обход проверил бы пустоту."
                + Environment.NewLine
                + report.Describe()
        );
    }
}
