using MARS.Shared.Constants.Steam;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Infrastructure.Clients;
using MARS.Steam.Infrastructure.External;
using MARS.Steam.Infrastructure.Health;
using MARS.Steam.Infrastructure.Security;
using MARS.Steam.Infrastructure.Steam;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Steam.Infrastructure.DependencyInjection;

public static class SteamIntegrationExtensions
{
    /// <summary>
    /// Внешние зависимости сервиса: SteamKit2, справочник Steam, gRPC-каналы и
    /// обработка presence.
    /// </summary>
    /// <remarks>
    /// Адреса gRPC приходят из общих <c>Grpc:Endpoints</c> — их регистрирует
    /// <c>AddMarsGrpcClient</c> в Host. Здесь только то, что принадлежит
    /// MARS.Steam.
    /// </remarks>
    public static IServiceCollection AddSteamIntegration(this IServiceCollection services)
    {
        services.AddHttpClient(
            SteamStoreAppNamesConstants.HttpClientName,
            client =>
            {
                client.BaseAddress = new Uri("https://store.steampowered.com/");
                client.Timeout = TimeSpan.FromSeconds(10);
            }
        );

        services.AddHttpClient(
            SteamCommunityProfileResolverConstants.HttpClientName,
            client =>
            {
                client.BaseAddress = new Uri("https://steamcommunity.com/");
                client.Timeout = TimeSpan.FromSeconds(10);
            }
        );

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<SteamConnectionState>();
        services.AddSingleton<SteamHealthCheck>();

        // Одна сессия Steam на процесс: параллельные входы под одним токеном
        // Steam воспринимает как вторую сессию и выбивает первую.
        services.AddSingleton<ISteamSession, SteamSession>();
        services.AddSingleton<ISteamAuthTicketProvider>(provider =>
            provider.GetRequiredService<ISteamSession>() as ISteamAuthTicketProvider
            ?? throw new InvalidOperationException(
                "ISteamSession должен реализовывать ISteamAuthTicketProvider."
            )
        );

        // Данные лобби спрашивает та же сессия: отдельного подключения к Steam
        // для этого не нужно.
        services.AddSingleton<ISteamLobbyDetailsProvider>(provider =>
            provider.GetRequiredService<ISteamSession>() as ISteamLobbyDetailsProvider
            ?? throw new InvalidOperationException(
                "ISteamSession должен реализовывать ISteamLobbyDetailsProvider."
            )
        );
        services.AddSingleton<ISteamLoginSession, SteamLoginSession>();

        services.AddSingleton<ISteamMessageSender, GrpcSteamMessageSender>();
        services.AddSingleton<ISteamAppNameResolver, SteamStoreAppNames>();
        services.AddSingleton<ISteamProfileResolver, SteamCommunityProfileResolver>();
        services.AddSingleton<IOutboundRateLimiter, InMemoryOutboundRateLimiter>();
        services.AddSingleton<ITokenProtector, DataProtectionTokenProtector>();
        services.AddSingleton<ISteamPresenceProcessor, SteamPresenceProcessor>();
        services.AddSingleton<ISteamInviteProcessor, SteamInviteProcessor>();
        services.AddSingleton<ISteamStatusService, SteamStatusService>();
        services.AddSingleton<ISteamTargetStateFactory, SteamTargetStateFactory>();

        return services;
    }
}
