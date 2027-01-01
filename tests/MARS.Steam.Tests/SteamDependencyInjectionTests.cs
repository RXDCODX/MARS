using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Infrastructure.Clients;
using MARS.Steam.Infrastructure.DependencyInjection;
using MARS.Steam.Infrastructure.External;
using MARS.Steam.Infrastructure.Health;
using MARS.Steam.Infrastructure.Postgres.DependencyInjection;
using MARS.Steam.Infrastructure.Postgres.Repositories;
using MARS.Steam.Infrastructure.Security;
using MARS.Steam.Infrastructure.Steam;
using MARS.Steam.Infrastructure.Workers;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Steam.Tests;

/// <summary>
/// Регистрации DI: сервис должен получить сессию, обработчик и репозитории
/// одиночками, не поднимая хост.
/// </summary>
public sealed class SteamDependencyInjectionTests
{
    [Fact]
    public void IntegrationRegistersSessionProcessingAndLogin()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSteamIntegration();

        AssertRegistered<ISteamSession, SteamSession>(services);
        AssertRegistered<ISteamLoginSession, SteamLoginSession>(services);
        AssertRegistered<ISteamPresenceProcessor, SteamPresenceProcessor>(services);
        AssertRegistered<ISteamInviteProcessor, SteamInviteProcessor>(services);
        AssertRegistered<ISteamStatusService, SteamStatusService>(services);
        AssertRegistered<ISteamTargetStateFactory, SteamTargetStateFactory>(services);
        AssertRegistered<ISteamMessageSender, GrpcSteamMessageSender>(services);
        AssertRegistered<ISteamAppNameResolver, SteamStoreAppNames>(services);
        AssertRegistered<ISteamProfileResolver, SteamCommunityProfileResolver>(services);
        AssertRegistered<IOutboundRateLimiter, InMemoryOutboundRateLimiter>(services);
        AssertRegistered<ITokenProtector, DataProtectionTokenProtector>(services);
        AssertRegistered<SteamHealthCheck, SteamHealthCheck>(services);
    }

    [Fact]
    public void PersistenceRegistersAllRepositoriesAsSingletons()
    {
        var services = new ServiceCollection();

        services.AddSteamPersistence();

        AssertRegistered<ISteamAccountRepository, SteamAccountRepository>(services);
        AssertRegistered<ISteamStreamerRepository, SteamStreamerRepository>(services);
        AssertRegistered<ISteamTargetRepository, SteamTargetRepository>(services);
        AssertRegistered<ISteamAppNameRepository, SteamAppNameRepository>(services);
        AssertRegistered<ISteamServiceSettingsRepository, SteamServiceSettingsRepository>(services);
    }

    private static void AssertRegistered<TService, TImplementation>(IServiceCollection services)
    {
        var descriptor = Assert.Single(
            services,
            service => service.ServiceType == typeof(TService)
        );

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Equal(typeof(TImplementation), descriptor.ImplementationType);
    }
}
