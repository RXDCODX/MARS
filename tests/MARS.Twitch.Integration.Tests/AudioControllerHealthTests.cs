using MARS.Platform.Infrastructure.Http;

namespace MARS.Twitch.Integration.Tests;

public sealed class AudioControllerHealthTests
{
    [Fact]
    public async Task RealClientChecksLiveAudioController()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AudioControllerHostFixture.StartAsync(cancellationToken);
        var client = host.CreateClient();

        Assert.True(await client.CheckHealthAsync(cancellationToken));
        Assert.Equal(host.BaseUrl, client.ServiceEndpoint);
    }
}
