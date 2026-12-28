using MARS.Settings.Application;
using MARS.Settings.Infrastructure.Postgres.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MARS.Settings.Host;

public static class DiscordHealthCheckSettingServiceCollectionExtensions
{
    public static IServiceCollection AddDiscordHealthCheckSettingServices(
        this IServiceCollection services
    )
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<
            IDiscordHealthCheckSettingRepository,
            DiscordHealthCheckSettingRepository
        >();
        services.AddScoped<DiscordHealthCheckSettingService>();

        return services;
    }
}
