using MARS.Discord.Application.Ports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MARS.Discord.Infrastructure.Services.HealthCheck;

/// <summary>Регистрация пробы техканала и health check gateway Discord.</summary>
public static class DiscordHealthCheckServiceCollectionExtensions
{
    public static IServiceCollection AddDiscordHealthProbe(this IServiceCollection services)
    {
        services.AddHttpClient<IDiscordProbeRestClient, DiscordProbeRestClient>(client =>
        {
            client.BaseAddress = new Uri(
                MARS.Shared.Constants.Discord.DiscordHealthProbeConstants.DiscordApiBaseUrl
            );
            client.Timeout = Timeout.InfiniteTimeSpan;
        });

        services.AddSingleton<DiscordHealthProbeService>();
        services.AddSingleton<IDiscordHealthProbeService>(provider =>
            provider.GetRequiredService<DiscordHealthProbeService>()
        );
        services.AddHostedService(provider =>
            provider.GetRequiredService<DiscordHealthProbeService>()
        );

        services
            .AddHealthChecks()
            .AddCheck<DiscordGatewayHealthCheck>(
                "discord-gateway",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"]
            );

        return services;
    }
}
