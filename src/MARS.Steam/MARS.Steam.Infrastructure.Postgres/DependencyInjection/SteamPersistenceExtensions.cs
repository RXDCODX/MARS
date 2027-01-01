using MARS.Steam.Application.Ports;
using MARS.Steam.Infrastructure.Postgres.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Steam.Infrastructure.Postgres.DependencyInjection;

public static class SteamPersistenceExtensions
{
    /// <summary>
    /// Репозитории сервиса. Контекст регистрируется отдельно
    /// (<c>AddMarsDbContext</c>), здесь только реализации портов.
    /// </summary>
    /// <remarks>
    /// Репозитории — одиночки: контекст создаётся на каждый вызов через
    /// <c>IDbContextFactory</c>, поэтому держать их в scoped-скоупе нечего, а
    /// фоновый цикл и хаб пользуются ими из разных мест.
    /// </remarks>
    public static IServiceCollection AddSteamPersistence(this IServiceCollection services)
    {
        services.AddSingleton<ISteamAccountRepository, SteamAccountRepository>();
        services.AddSingleton<ISteamStreamerRepository, SteamStreamerRepository>();
        services.AddSingleton<ISteamTargetRepository, SteamTargetRepository>();
        services.AddSingleton<ISteamAppNameRepository, SteamAppNameRepository>();
        services.AddSingleton<ISteamServiceSettingsRepository, SteamServiceSettingsRepository>();

        return services;
    }
}
