using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Settings.Api.Grpc;
using MARS.Settings.Application;
using MARS.Settings.Infrastructure.Postgres.Data;
using MARS.Settings.Infrastructure.Postgres.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MARS.Settings.Host;

public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Имя строки подключения обязано совпадать в AddMarsDefaults и
        // AddMarsDbContext: иначе readiness зелёный при недоступной базе.
        builder.AddMarsDefaults("MARS.Settings", "SettingsDb");
        builder.AddMarsGrpcHosting();

        builder.Services.AddMarsDbContext<SettingsDbContext>(
            builder.Configuration,
            "settings",
            "SettingsDb"
        );

        // Время приходит из TimeProvider: тесты двигают его сами.
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddScoped<ILinkRuleRepository, LinkRuleRepository>();
        builder.Services.AddScoped<LinkRuleService>();

        builder.Services.AddControllers();

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapControllers();

        app.MapGrpcService<LinkRulesGrpcService>()
            .RequireAuthorization(ServiceAuthExtensions.PolicyName);

        // Миграции применяются ДО старта хоста: иначе первое чтение правил
        // потребителем получит 42P01 — таблиц ещё нет.
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
