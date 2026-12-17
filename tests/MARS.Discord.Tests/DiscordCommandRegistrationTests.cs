using MARS.Discord.Application.Ports;
using MARS.Discord.Host;
using MARS.Discord.Infrastructure.Services.CommandForwarder;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.PlayRequest;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace MARS.Discord.Tests;

public class DiscordCommandRegistrationTests
{
    [Fact]
    public void PlayRequestServiceIsSharedWithCommandForwarder()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions();
        services.AddSingleton<IDiscordGatewayService>(_ => Mock.Of<IDiscordGatewayService>());
        services.AddSingleton<IYouTubeResolver>(_ => Mock.Of<IYouTubeResolver>());
        services.AddSingleton<DiscordPlayAudioCacheService>();
        services.AddSingleton(Mock.Of<IBusinessActivityLogger>());
        services.AddDiscordCommandServices();

        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }
        );

        var hosted = provider.GetServices<IHostedService>().ToArray();
        var playRequest = Assert.Single(hosted.OfType<DiscordPlayRequestService>());
        var forwarder = Assert.Single(hosted.OfType<DiscordCommandForwarderService>());

        Assert.Same(playRequest, provider.GetRequiredService<DiscordPlayRequestService>());
        Assert.NotNull(forwarder);
    }
}
