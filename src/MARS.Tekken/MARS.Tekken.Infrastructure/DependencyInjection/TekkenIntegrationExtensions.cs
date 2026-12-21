using MARS.Shared.Constants.Tekken;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Application.Services;
using MARS.Tekken.Infrastructure.Cosmos;
using MARS.Tekken.Infrastructure.Security;
using MARS.Tekken.Infrastructure.Steam;
using MARS.Tekken.Infrastructure.Workers;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Tekken.Infrastructure.DependencyInjection;

public static class TekkenIntegrationExtensions
{
    public static IServiceCollection AddTekkenIntegration(this IServiceCollection services)
    {
        services.AddHttpClient(
            TekkenCosmosClientConstants.HttpClientName,
            client =>
            {
                client.Timeout = TimeSpan.FromSeconds(20);
            }
        );

        services.AddHttpClient(
            SteamPublicProfileClientConstants.HttpClientName,
            client =>
            {
                client.BaseAddress = new Uri("https://steamcommunity.com/");
                client.Timeout = TimeSpan.FromSeconds(10);
            }
        );

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<TekkenPollSignal>();
        services.AddSingleton<ITekkenSessionProtector, DataProtectionSessionProtector>();
        services.AddSingleton<ITekkenApiClient, TekkenCosmosClient>();
        services.AddSingleton<ISteamProfileClient, SteamPublicProfileClient>();
        services.AddSingleton<ISteamAuthTicketProvider, GrpcSteamAuthTicketProvider>();
        services.AddSingleton<TekkenService>();
        services.AddHostedService<TekkenPollingWorker>();

        return services;
    }
}
