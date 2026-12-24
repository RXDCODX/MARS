using MARS.Discord.Api.Services;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.CommandForwarder;
using MARS.Discord.Infrastructure.Services.CommandMenu;
using MARS.Discord.Infrastructure.Services.Interaction;
using MARS.Discord.Infrastructure.Services.PlayRequest;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Discord.Host;

public static class DiscordCommandServiceCollectionExtensions
{
    public static IServiceCollection AddDiscordCommandServices(this IServiceCollection services)
    {
        services.AddSingleton<IDiscordInteractionRegistry, DiscordInteractionRegistry>();
        services.AddSingleton<IDiscordInteractionDelivery, DiscordInteractionDelivery>();
        services.AddSingleton<IDiscordGuildCommandSync, DiscordGuildCommandSync>();
        services.AddSingleton<IDiscordCommandMenuPublisher, DiscordCommandMenuPublisher>();
        services.AddHostedService<DiscordCommandMenuSyncHostedService>();

        // Forwarder внедряет конкретный DiscordPlayRequestService, поэтому один
        // экземпляр должен обслуживать и сообщения, и interaction-сессии /play.
        services.AddSingleton<DiscordPlayRequestService>();
        services.AddHostedService(sp => sp.GetRequiredService<DiscordPlayRequestService>());

        services.AddSingleton<DiscordSlashCommandHandler>();
        services.AddSingleton<DiscordCommandForwarderService>();
        services.AddHostedService(sp => sp.GetRequiredService<DiscordCommandForwarderService>());

        return services;
    }
}
