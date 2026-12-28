using System.Net;
using MARS.TestKit.Hosting;

namespace MARS.Discord.Integration.Tests;

public sealed class HostStartupTests
{
    /// <summary>
    /// Без токена Discord gateway обязан быть Unhealthy: именно так прод-инцидент
    /// с незапущенным gateway становится видимым в readiness, а не маскируется
    /// зелёным healthy контейнера.
    /// </summary>
    [Fact]
    public async Task RealHostStartsAndReportsDiscordReadinessUnhealthyWithoutToken()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.Discord/MARS.Discord.Host/MARS.Discord.Host.csproj",
            usesDatabase: false,
            connectionName: null,
            usesRabbitMq: true,
            extraArguments: [],
            cancellationToken: cancellationToken
        );
        using var http = new HttpClient { BaseAddress = scenario.BaseAddress };

        using var live = await http.GetAsync("health/live", cancellationToken);
        var body = await live.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(live.IsSuccessStatusCode, body);

        using var ready = await http.GetAsync("health/ready", cancellationToken);
        var readyBody = await ready.Content.ReadAsStringAsync(cancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Contains("Unhealthy", readyBody, StringComparison.OrdinalIgnoreCase);
        Assert.False(await scenario.IsReadyAsync(cancellationToken));
    }
}
