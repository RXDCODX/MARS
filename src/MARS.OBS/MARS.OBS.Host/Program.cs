using MARS.OBS.Application.Configuration;
using MARS.OBS.Application.Ports;
using MARS.OBS.Infrastructure.Services;
using MARS.OBS.Infrastructure.Workers;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Shared.Constants.OBS;

// Хаб оверлея и broadcaster TelegramusEvent из MARS.OBS убраны вместе с
// TestAlertsController. Сервис держал свой экземпляр EventBroadcaster, и
// отладочная отправка алертов попадала только в него: до подписки gRPC и
// подписки SignalR оверлея получали два непересекающихся набора событий.
// Оверлей теперь единственный источник подписки — MARS.Alerts.

namespace MARS.OBS.Host;

public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.OBS");

        builder.Services.Configure<ObsConfiguration>(
            builder.Configuration.GetSection(ObsConfigurationConstants.SectionName)
        );
        builder.Services.AddHttpClient();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IObsWebSocketClient, ObsWebSocketClient>();
        builder.Services.AddSingleton<IObsService, ObsWebSocketService>();
        builder.Services.AddHostedService<ObsBrowserRecoveryWorker>();
        builder.Services.AddControllers();

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapControllers();
        app.MapGet("/", () => "MARS.OBS is running");

        EnsurePauseImageDirectoryExists(app);

        // Миграции применяются ДО старта хоста: иначе фоновые сервисы успевают
        // обратиться к ещё не созданным таблицам (42P01).
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }

    private static void EnsurePauseImageDirectoryExists(WebApplication app)
    {
        var webRootPath = app.Environment.WebRootPath;
        if (string.IsNullOrWhiteSpace(webRootPath) || !Directory.Exists(webRootPath))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.Combine(webRootPath, ".obs"));
        }
        catch (Exception exception)
        {
            app.Logger.LogWarning(exception, "Failed to ensure .obs directory in webroot");
        }
    }
}
