using MARS.TestKit.Hosting;
using Microsoft.AspNetCore.SignalR.Client;

namespace MARS.Alerts.Integration.Tests;

/// <summary>
/// Регрессия: оверлей зовёт <c>MuteAll</c> без аргументов. SignalR не
/// поддерживает необязательные параметры, поэтому вызов обязан доходить до
/// AudioController и применять его дефолтные исключения (OBS и его браузерные
/// источники), а не молча отклоняться протоколом.
/// </summary>
public sealed class OverlayHubMuteIntegrationTests
{
    [Fact]
    public async Task MuteAllWithoutArguments_ReachesAudioControllerWithDefaultExclusions()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var audioController = await AudioControllerHostFixture.StartAsync(
            cancellationToken
        );
        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.Alerts/MARS.Alerts.Api/MARS.Alerts.Api.csproj",
            usesDatabase: true,
            connectionName: "AlertsDb",
            usesRabbitMq: true,
            extraArguments:
            [
                $"--AudioController:BaseUrl={audioController.BaseUrl}",
                $"--ServiceAuth:ApiKey={AudioControllerHostFixture.ApiKey}",
            ],
            cancellationToken: cancellationToken
        );

        await using var overlay = new HubConnectionBuilder()
            .WithUrl(new Uri(scenario.BaseAddress, "hubs/overlay"))
            .Build();
        await overlay.StartAsync(cancellationToken);

        await overlay.InvokeAsync("MuteAll", cancellationToken);

        // Конфигурационный binder добавляет массив из appsettings к значениям
        // по умолчанию, поэтому сравниваем без учёта повторов.
        Assert.Equal(
            ["obs64", "obs32", "obs-browser-page"],
            audioController.Mixer.LastExcludedProcessNames.Distinct()
        );
    }
}
