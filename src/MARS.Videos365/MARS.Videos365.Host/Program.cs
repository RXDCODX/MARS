using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Videos365;
using MARS.Videos365.Application.Configuration;
using MARS.Videos365.Application.Ports;
using MARS.Videos365.Application.Services;
using MARS.Videos365.Infrastructure.Data;
using MARS.Videos365.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace MARS.Videos365.Host;

public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.Videos365", "Videos365Db");

        builder.Services.AddMarsDbContext<Videos365DbContext>(
            builder.Configuration,
            "videos365",
            "Videos365Db"
        );

        builder.Services.AddHttpClient();

        builder.Services.Configure<Config365>(
            builder.Configuration.GetSection(Config365Constants.SectionName)
        );

        builder.Services.AddMarsGrpcClient();

        builder.Services.AddSingleton<IDnsResolver, SystemDnsResolver>();

        // Проверка сайта stateless: DNS, HTTP-клиент и логгер — синглтоны, а
        // контекста нет. Воркер ниже — тоже синглтон, и при scoped-зависимости
        // ValidateScopes роняет контейнер в Development.
        builder.Services.AddSingleton<SiteAvailabilityChecker>();

        builder.Services.AddSingleton<SiteUnavailableNotifier>(sp =>
            new(
                sp.GetRequiredService<IMarsGrpcClient>(),
                sp.GetRequiredService<ILogger<SiteUnavailableNotifier>>()
            )
        );

        builder.Services.AddHostedService<Worker365>();

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapGet("/", () => "MARS.Videos365 is running");

        // Миграции применяются ДО старта хоста: иначе фоновые сервисы успевают
        // обратиться к ещё не созданным таблицам (42P01).
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
