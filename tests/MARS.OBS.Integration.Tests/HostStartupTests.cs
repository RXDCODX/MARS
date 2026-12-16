using MARS.TestKit.Hosting;

namespace MARS.OBS.Integration.Tests;

public sealed class HostStartupTests
{
    [Fact]
    public async Task RealHostStartsAndAnswersHealth()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await HostProcess.StartAsync(
            "src/MARS.OBS/MARS.OBS.Host/MARS.OBS.Host.csproj",
            ["--RabbitMq:Host="],
            cancellationToken
        );
        using var http = new HttpClient { BaseAddress = host.BaseAddress };

        using var root = await http.GetAsync("health/live", cancellationToken);
        var body = await root.Content.ReadAsStringAsync(cancellationToken);

        Assert.True(root.IsSuccessStatusCode, body);
        Assert.False(string.IsNullOrWhiteSpace(body));
        Assert.True(await host.IsReadyAsync(cancellationToken));
    }
}
