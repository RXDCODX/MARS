using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Constants.Shikimori;
using MARS.Shikimori.Application.Configuration;
using MARS.Shikimori.Application.Ports;
using MARS.Shikimori.Application.Services;
using MARS.Shikimori.Infrastructure.Clients;
using MARS.Shikimori.Infrastructure.Data;
using MARS.Shikimori.Infrastructure.Persistence;
using MARS.Shikimori.Infrastructure.RateLimiting;

namespace MARS.Shikimori.Host;

public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Имя строки подключения обязано совпадать в AddMarsDefaults и
        // AddMarsDbContext: иначе readiness зелёный при недоступной базе.
        builder.AddMarsDefaults("MARS.Shikimori", "ShikimoriDb");
        builder.AddMarsGrpcHosting();
        builder.Services.AddMarsGrpcClient();

        builder.Services.AddMarsDbContext<ShikimoriDbContext>(
            builder.Configuration,
            "shikimori",
            "ShikimoriDb"
        );

        // Клиент Shikimori и его рейт-лимитер живут только здесь: во всех
        // остальных сервисах находятся HTTP-клиенты этого сервиса.
        builder.Services.Configure<ShikimoriSettings>(
            builder.Configuration.GetSection(ShikimoriSettingsConstants.SectionName)
        );
        builder.Services.Configure<ShikimoriClientOptions>(
            builder.Configuration.GetSection(ShikimoriClientOptionsConstants.SectionName)
        );
        builder.Services.AddSingleton<IShikimoriClient, ShikimoriSharpClient>();
        builder.Services.AddSingleton<IShikimoriRateLimiter, ShikimoriRateLimiter>();
        builder.Services.AddSingleton<ShikimoriService>();
        builder.Services.AddSingleton<IShikimoriCatalog, ShikimoriCatalog>();

        builder.Services.AddControllers();

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapControllers();

        app.MapGrpcService<MARS.Shikimori.Host.Grpc.ShikimoriGrpcService>()
            .RequireAuthorization(ServiceAuthExtensionsConstants.PolicyName);
        app.MapGet("/", () => "MARS.Shikimori is running");

        // Миграции применяются ДО старта хоста: иначе фоновые обращения
        // получат 42P01 — таблиц ещё нет.
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
