using MARS.Settings.Application;
using MARS.Settings.Infrastructure.Postgres.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MARS.Settings.Host;

/// <summary>
/// Хранилище правил замены ссылок: репозиторий и сценарии панели.
/// </summary>
/// <remarks>
/// Регистрации вынесены из <see cref="Program"/> в extension, чтобы тест собирал
/// контейнер этим же кодом, а не копией: копия в тесте осталась бы зелёной и
/// после того, как прод-контейнер разучился разрешать зависимость.
/// </remarks>
public static class LinkRuleServiceCollectionExtensions
{
    /// <summary>Регистрирует репозиторий правил и <see cref="LinkRuleService"/>.</summary>
    public static IServiceCollection AddLinkRuleServices(this IServiceCollection services)
    {
        // Время приходит из TimeProvider: тесты двигают его сами.
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ILinkRuleRepository, LinkRuleRepository>();
        services.AddScoped<LinkRuleService>();

        return services;
    }
}
