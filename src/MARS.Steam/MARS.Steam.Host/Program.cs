using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Steam.Api.Grpc;
using MARS.Steam.Api.Hubs;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Infrastructure.DependencyInjection;
using MARS.Steam.Infrastructure.Health;
using MARS.Steam.Infrastructure.Postgres.Data;
using MARS.Steam.Infrastructure.Postgres.DependencyInjection;
using MARS.Steam.Infrastructure.Workers;
using Microsoft.AspNetCore.DataProtection;

namespace MARS.Steam.Host;

public class Program
{
    /// <summary>
    /// Точка перехвата собранного приложения: тест забирает хост, чтобы
    /// остановить его без ожидания сигнала завершения.
    /// </summary>
    internal static Action<WebApplication>? ApplicationBuilt;

    internal static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.Steam", "SteamDb");
        builder.AddMarsGrpcHosting();

        builder.Services.AddMarsDbContext<SteamDbContext>(
            builder.Configuration,
            "steam",
            "SteamDb"
        );
        builder.Services.AddSteamPersistence();
        builder.Services.AddSteamIntegration();

        // Исходящие вызовы Discord и TwitchCore: адреса берутся из общего
        // Grpc:Endpoints, ключ сервиса ставит общий интерсептор.
        builder.Services.AddMarsGrpcClient();

        // Refresh token Steam шифруется ключами Data Protection. Каталог задан
        // окружением и смонтирован томом: дефолтный key ring живёт в контейнере,
        // исчезает при пересоздании, и сохранённый токен не расшифровать.
        var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
        {
            var dataProtectionKeysDirectory = new DirectoryInfo(dataProtectionKeysPath);
            dataProtectionKeysDirectory.Create();
            builder
                .Services.AddDataProtection()
                .SetApplicationName("MARS.Steam")
                .PersistKeysToFileSystem(dataProtectionKeysDirectory);
        }
        else
        {
            builder.Services.AddDataProtection();
        }

        builder.Services.AddSingleton<SteamSettingsService>();
        builder.Services.AddSingleton<ISteamStateNotifier, SteamHubNotifier>();
        builder.Services.AddHostedService<SteamPresenceWorker>();
        builder.Services.AddControllers();
        builder.Services.AddMarsSignalR();

        // Отозванный токен — degraded, а не unhealthy: иначе контейнер вышел бы
        // из строя вместе с экраном, где токен меняют.
        builder.Services.AddHealthChecks().AddCheck<SteamHealthCheck>("steam", tags: ["ready"]);

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapControllers();
        app.MapHub<SteamHub>("/hubs/steam");
        app.MapGrpcService<SteamAuthGrpcService>()
            .RequireAuthorization(ServiceAuthExtensionsConstants.PolicyName);
        app.MapGet("/", () => "MARS.Steam is running");
        ApplicationBuilt?.Invoke(app);

        // Миграции применяются ДО старта хоста: фоновый цикл иначе успевает
        // обратиться к ещё не созданным таблицам.
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
