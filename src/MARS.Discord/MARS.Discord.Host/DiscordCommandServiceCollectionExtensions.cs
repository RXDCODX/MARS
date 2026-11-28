using MARS.Discord.Infrastructure.Services.CommandForwarder;
using MARS.Discord.Infrastructure.Services.PlayRequest;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Discord.Host;

public static class DiscordCommandServiceCollectionExtensions
{
    public static IServiceCollection AddDiscordCommandServices(this IServiceCollection services)
    {
        // Forwarder внедряет конкретный DiscordPlayRequestService, поэтому один
        // экземпляр должен обслуживать и сообщения, и interaction-сессии /play.
        services.AddSingleton<DiscordPlayRequestService>();
        services.AddHostedService(sp => sp.GetRequiredService<DiscordPlayRequestService>());

        services.AddSingleton<DiscordCommandForwarderService>();
        services.AddHostedService(sp => sp.GetRequiredService<DiscordCommandForwarderService>());

        return services;
    }
}
