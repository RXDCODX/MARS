using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MARS.Discord.Host;

public static class DiscordGatewayServiceCollectionExtensions
{
    public static IServiceCollection AddDiscordGateway(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        // Один экземпляр на все интерфейсы и hosted-подключение: отдельные
        // регистрации создавали второй, никогда не подключённый клиент, и
        // список каналов гильдий всегда был пустым.
        services.AddSingleton<DiscordGatewayService>();
        services.AddSingleton<IDiscordGatewayService>(provider =>
            provider.GetRequiredService<DiscordGatewayService>()
        );
        services.AddSingleton<IDiscordGatewayStatus>(provider =>
            provider.GetRequiredService<DiscordGatewayService>()
        );
        services.AddHostedService(provider => provider.GetRequiredService<DiscordGatewayService>());

        return services;
    }
}
