using MARS.TestKit.Hosting;

namespace MARS.SoundRequest.Integration.Tests;

public sealed class HostStartupTests
{
    [Fact]
    public async Task RealHostStartsAndAnswersHealth()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.SoundRequest/MARS.SoundRequest.Host/MARS.SoundRequest.Host.csproj",
            usesDatabase: true,
            connectionName: "MediaDb",
            usesRabbitMq: true,
            extraArguments: [],
            cancellationToken: cancellationToken
        );
        using var http = new HttpClient { BaseAddress = scenario.BaseAddress };

        using var root = await http.GetAsync("health/live", cancellationToken);
        var body = await root.Content.ReadAsStringAsync(cancellationToken);

        Assert.True(root.IsSuccessStatusCode, body);
        Assert.True(await scenario.IsReadyAsync(cancellationToken), body);
    }
}
