using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Grpc.Settings;
using MARS.Platform.Infrastructure.Grpc.Steam;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Contracts.Admin;
using MARS.Shared.Contracts.Alerts.Control;
using MARS.Shared.Contracts.Commands.Control;
using MARS.Shared.Contracts.Discord.Control;
using MARS.Shared.Contracts.MediaStorage;
using MARS.Shared.Contracts.Settings.Control;
using MARS.Shared.Contracts.Shikimori;
using MARS.Shared.Contracts.SoundRequest.Control;
using MARS.Shared.Contracts.Steam;
using MARS.Shared.Contracts.TelegramAdmin;
using MARS.Shared.Contracts.TelegramMessage;
using MARS.Shared.Contracts.Tts.Control;
using MARS.Shared.Contracts.Twitch.Control;
using MARS.Shared.Contracts.WaifuGacha.Control;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Shared.Tests.Grpc;

public class MarsGrpcClientTests
{
    [Fact]
    public void SelfService_CannotAccessOwnGrpcProperty()
    {
        var identity = new ServiceIdentity("MARS.Telegram");
        var client = new MarsGrpcClient(null!, identity);

        var exception = Assert.Throws<InvalidOperationException>(() => _ = client.Telegram);

        Assert.Contains("self-call", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DifferentService_CanAccessTelegramFacade()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IServiceIdentity>(new ServiceIdentity("MARS.Alerts"));
        services.Configure<GrpcOptions>(options =>
        {
            options.Endpoints["Telegram"] = "http://telegram:8081";
        });
        services.AddMarsGrpcClient();

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        var first = client.Telegram;
        var second = client.Telegram;

        Assert.Same(first, second);
        Assert.IsAssignableFrom<ITelegramApi>(first);
    }

    [Theory]
    [InlineData("MARS.Twitch")]
    [InlineData("Twitch")]
    [InlineData("MARS.TwitchCore")]
    [InlineData("TwitchCore")]
    public void TwitchAliasesCannotCallTwitchFacade(string serviceName)
    {
        var identity = new ServiceIdentity(serviceName);
        var client = new MarsGrpcClient(null!, identity);

        var exception = Assert.Throws<InvalidOperationException>(() => _ = client.Twitch);

        Assert.Contains("self-call", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("MARS.Settings")]
    [InlineData("Settings")]
    public void SettingsAliasesCannotCallSettingsFacade(string serviceName)
    {
        var identity = new ServiceIdentity(serviceName);
        var client = new MarsGrpcClient(null!, identity);

        var exception = Assert.Throws<InvalidOperationException>(() => _ = client.Settings);

        Assert.Contains("self-call", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("MARS.Admin")]
    [InlineData("Admin")]
    public void AdminAliasesCannotCallAdminFacade(string serviceName)
    {
        var identity = new ServiceIdentity(serviceName);
        var client = new MarsGrpcClient(null!, identity);

        var exception = Assert.Throws<InvalidOperationException>(() => _ = client.AdminConstants);

        Assert.Contains("self-call", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("MARS.Steam")]
    [InlineData("Steam")]
    public void SteamAliasesCannotCallSteamAuthFacade(string serviceName)
    {
        var identity = new ServiceIdentity(serviceName);
        var client = new MarsGrpcClient(null!, identity);

        var exception = Assert.Throws<InvalidOperationException>(() => _ = client.SteamAuth);

        Assert.Contains("self-call", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DifferentService_CanAccessSteamAuthFacade()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IServiceIdentity>(new ServiceIdentity("MARS.Tekken"));
        services.AddMarsGrpcClient();

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        Assert.IsAssignableFrom<ISteamAuthApi>(client.SteamAuth);
    }

    [Fact]
    public void DifferentService_CanAccessSettingsFacade()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IServiceIdentity>(new ServiceIdentity("MARS.Telegram"));
        services.AddMarsGrpcClient();

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        Assert.IsAssignableFrom<ILinkRulesApi>(client.Settings);
    }

    [Fact]
    public void DifferentService_CanAccessAdminConstantsFacade()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IServiceIdentity>(new ServiceIdentity("MARS.Alerts"));
        services.Configure<GrpcOptions>(options =>
            options.Endpoints["Admin"] = "http://admin:8081"
        );
        services.AddMarsGrpcClient();

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        Assert.IsAssignableFrom<IAdminConstantOverrideApi>(client.AdminConstants);
    }

    [Theory]
    [InlineData(typeof(ConstantOverrideService.ConstantOverrideServiceClient))]
    [InlineData(typeof(AlertsControlService.AlertsControlServiceClient))]
    [InlineData(typeof(CommandsControlService.CommandsControlServiceClient))]
    [InlineData(typeof(WaifuGachaService.WaifuGachaServiceClient))]
    [InlineData(typeof(TwitchControlService.TwitchControlServiceClient))]
    [InlineData(typeof(ShikimoriService.ShikimoriServiceClient))]
    [InlineData(typeof(MediaStorageService.MediaStorageServiceClient))]
    [InlineData(typeof(DiscordMessageService.DiscordMessageServiceClient))]
    [InlineData(typeof(TelegramAdminService.TelegramAdminServiceClient))]
    [InlineData(typeof(TelegramMessageService.TelegramMessageServiceClient))]
    [InlineData(typeof(SoundRequestControlService.SoundRequestControlServiceClient))]
    [InlineData(typeof(TtsControlService.TtsControlServiceClient))]
    [InlineData(typeof(LinkRulesService.LinkRulesServiceClient))]
    [InlineData(typeof(SteamAuthService.SteamAuthServiceClient))]
    public void EveryGrpcFacadeHasRegisteredGeneratedClient(Type clientType)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IServiceIdentity>(new ServiceIdentity("MARS.Shared.Tests"));
        services.Configure<GrpcOptions>(options =>
            options.Endpoints["Admin"] = "http://admin:8081"
        );
        services.AddMarsGrpcClient();

        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService(clientType));
    }

    [Fact]
    public async Task MissingEndpoint_ThrowsWhenFacadeIsUsed()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IServiceIdentity>(new ServiceIdentity("MARS.Alerts"));
        services.Configure<GrpcOptions>(options => options.Endpoints.Clear());
        services.AddMarsGrpcClient();

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.Telegram.Messages.SendAsync(1, "x", TestContext.Current.CancellationToken)
        );
    }
}
