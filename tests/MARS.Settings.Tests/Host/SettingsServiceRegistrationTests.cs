using MARS.Settings.Api.Controllers;
using MARS.Settings.Api.Grpc;
using MARS.Settings.Application;
using MARS.Settings.Host;
using MARS.Settings.Infrastructure.Postgres.Data;
using MARS.Shared.Kernel.Observability;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace MARS.Settings.Tests.Host;

/// <summary>
/// Контейнер прод-регистраций правил замены ссылок.
/// </summary>
/// <remarks>
/// Собирается тем же extension, что вызывает <c>Program.cs</c>: копия регистраций
/// в тесте осталась бы зелёной и после того, как прод разучился разрешать
/// зависимость. Сборка контейнера в Production этого не проверяет
/// (<c>ValidateOnBuild</c> и <c>ValidateScopes</c> выключены), а панель и
/// gRPC-потребитель узнали бы о забытой регистрации только отказом запроса.
/// </remarks>
public class SettingsServiceRegistrationTests
{
    [Fact]
    public void LinkRuleServicesResolveFromTheirOwnRegistrations()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ILinkRuleRepository>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<LinkRuleService>());
        Assert.NotNull(
            scope.ServiceProvider.GetRequiredService<IDiscordHealthCheckSettingRepository>()
        );
        Assert.NotNull(
            scope.ServiceProvider.GetRequiredService<DiscordHealthCheckSettingService>()
        );
        Assert.NotNull(
            ActivatorUtilities.CreateInstance<DiscordHealthSettingGrpcService>(
                scope.ServiceProvider
            )
        );

        // gRPC-служба и контроллер не регистрируются в DI: их создаёт runtime
        // активатором по типу. Проверяем тот же путь, иначе тест утверждал бы
        // то, чего в проде не происходит.
        Assert.NotNull(
            ActivatorUtilities.CreateInstance<LinkRulesGrpcService>(scope.ServiceProvider)
        );
        Assert.NotNull(
            ActivatorUtilities.CreateInstance<LinkRulesController>(scope.ServiceProvider)
        );
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        // Внешние границы сервиса: база и журнал бизнес-активностей из
        // AddMarsDefaults. Тесту нужен только резолв конструкторов: подключение
        // к PostgreSQL и запись событий здесь не проверяются.
        services.AddSingleton(Mock.Of<IDbContextFactory<SettingsDbContext>>());
        services.AddSingleton(Mock.Of<IBusinessActivityLogger>());

        services.AddLinkRuleServices();
        services.AddDiscordHealthCheckSettingServices();

        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }
        );
    }
}
