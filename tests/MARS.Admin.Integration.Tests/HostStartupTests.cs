using MARS.TestKit.Hosting;

namespace MARS.Admin.Integration.Tests;

public sealed class HostStartupTests
{
    [Fact]
    public async Task RealHostStartsAndAnswersHealth()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.Admin/MARS.Admin.Api/MARS.Admin.Api.csproj",
            usesDatabase: true,
            connectionName: "AdminDb",
            usesRabbitMq: true,
            extraArguments: ["--ServiceAuth:ApiKey=integration-test-key"],
            cancellationToken: cancellationToken
        );
        using var http = new HttpClient { BaseAddress = scenario.BaseAddress };

        using var root = await http.GetAsync("health/live", cancellationToken);
        var body = await root.Content.ReadAsStringAsync(cancellationToken);

        Assert.True(root.IsSuccessStatusCode, body);
        Assert.True(await scenario.IsReadyAsync(cancellationToken), body);
    }
}
