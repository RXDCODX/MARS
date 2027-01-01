using System;
using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.Events.Extensions;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Constants.SoundRequest;
using MARS.Shared.Contracts.SoundRequest;
using MARS.SoundRequest.Api.Hubs;
using MARS.SoundRequest.Application.Configuration;
using MARS.SoundRequest.Application.Ports;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Host.Services.Caching;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Infrastructure.Services.SoundCloud;
using MARS.SoundRequest.Infrastructure.Services.Spotify;
using MARS.SoundRequest.Infrastructure.Services.YandexMusic;
using MARS.SoundRequest.Infrastructure.Services.YouTube;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace MARS.SoundRequest.Host;

public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.SoundRequest", "MediaDb");
        builder.AddMarsGrpcHosting();
        builder.Services.AddMarsGrpcClient();
        builder.AddMarsWolverine("MARS.SoundRequest", typeof(Program).Assembly);

        // Второй Swagger-документ с описанием SignalR-хабов: генератор клиента
        // берёт из него обёртки hubs/* (soundrequest).
        builder.AddMarsHubsSwagger("MARS.SoundRequest", typeof(SoundRequestHub).Assembly);

        // Configuration
        builder.Services.Configure<SoundRequestConfiguration>(
            builder.Configuration.GetSection(SoundRequestConfigurationConstants.SectionName)
        );
        builder.Services.Configure<SpotifyConfiguration>(
            builder.Configuration.GetSection(SpotifyConfigurationConstants.SectionName)
        );
        builder.Services.Configure<YouTubeCacheOptions>(
            builder.Configuration.GetSection(YouTubeCacheOptionsConstants.SectionName)
        );

        // Database
        builder.Services.AddMarsDbContext<MediaDbContext>(
            builder.Configuration,
            "media",
            "MediaDb"
        );

        // Подписки на состояние плеера и вызовы от плеера на странице идут через
        // широковещатель событий; транспорт до браузера — SignalR-хаб.
        builder.Services.AddMarsEventBroadcaster<SoundRequestEvent>();
        // Хаб звуковых запросов для браузера: события уже шли в широковещатель,
        // но до браузера доходили только по gRPC.
        //
        // AddMarsSignalR обязателен и не переносится в широковещатель: тот не
        // поднимает SignalR. Без него MapHub падает на старте с
        // «Unable to find the required services».
        //
        // Именно AddMarsSignalR, а не сырой AddSignalR: формат на проводе хабов
        // задаётся там — camelCase и перечисления именами. Со сырым состояние
        // плеера приходило бы числом, и проверка «плеер играет» не сходилась бы
        // никогда.
        builder.Services.AddMarsSignalR();
        builder.Services.AddHostedService<SoundRequestHubRelay>();

        builder.Services.AddYtDlpYouTube();

        // Services
        builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
        builder.Services.AddSingleton<BrowserTrackStore>();
        builder.Services.AddSingleton<BrowserTrackPresentation>();
        builder.Services.AddSingleton<BrowserTrackStateService>();
        builder.Services.AddSingleton<StateManager>();
        // Команды клиента: gRPC-сервис и хаб вызывают один и тот же код. Пока логика
        // жила в gRPC-сервисе, браузер до неё не дотягивался — пульт плеера и
        // видеоэкран шали в хаб, а методов у него не было.
        builder.Services.AddSingleton<ISoundRequestPlayback, SoundRequestPlayback>();
        builder.Services.AddSingleton<SoundRequestUserQueue>();
        builder.Services.AddSingleton<TrackEventRelay>();
        builder.Services.AddSingleton<SoundRequestNotifier>();
        builder.Services.AddSingleton<YouTubeCatalogService>();
        builder.Services.AddSingleton<SoundCloudResolver>();
        builder.Services.AddSingleton<YandexMusicResolver>();
        builder.Services.AddHttpClient<SpotifyApiClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
        });
        // Синглтон поверх transient-клиента: кеш токена Spotify живёт в экземпляре,
        // и новый клиент на каждый резолв терял бы его.
        builder.Services.AddSingleton<SpotifyResolver>();

        builder.Services.AddSingleton<YouTubeCacheRepository>();
        builder.Services.AddSingleton(sp => new YouTubeMediaCacheStore(
            sp.GetRequiredService<IOptions<YouTubeCacheOptions>>().Value
        ));
        builder.Services.AddSingleton<YouTubeMediaCacheService>();
        builder.Services.AddSingleton<IYouTubeMediaCache>(provider =>
            provider.GetRequiredService<YouTubeMediaCacheService>()
        );
        builder.Services.AddSingleton<YouTubeCacheRelay>();
        builder.Services.AddSingleton<YouTubeCacheStateApplier>();
        builder.Services.AddSingleton<YouTubeCacheWindowWorker>();
        builder.Services.AddHostedService(provider =>
            provider.GetRequiredService<YouTubeCacheStateApplier>()
        );

        builder.Services.AddSingleton<MainPlayer>();
        builder.Services.AddSingleton<SoundRequestCommandsService>();

        // SoundRequestPlayback (синглтон) зовёт плеер через IPlayerController.
        // Без этой строки интерфейс не зарегистрирован вовсе: в Development
        // контейнер падал на «Unable to resolve service for type
        // IPlayerController», а в Production падение ждало первого пропуска
        // трека. Алиас, а не AddSingleton<IPlayerController, MainPlayer>(): иначе
        // в контейнере окажется второй MainPlayer со своим SemaphoreSlim и своей
        // подпиской на события трека.
        builder.Services.AddSingleton<IPlayerController>(sp => sp.GetRequiredService<MainPlayer>());

        // SoundBar services удалены: координация mute переехала в MARS.Alerts
        // (SoundMuteCoordinator), который вызывает REST mute/unmute напрямую.

        // Hosted services: сначала подписчик событий кеша, затем плеер (сверяет
        // текущий трек на старте), затем воркер окна кеша.
        builder.Services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<MainPlayer>());
        builder.Services.AddHostedService<BrowserTrackExpiryWorker>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<YouTubeCacheWindowWorker>());

        builder.Services.AddControllers();

        var app = builder.Build();

        var cacheOptions = app.Services.GetRequiredService<IOptions<YouTubeCacheOptions>>().Value;
        foreach (var warning in cacheOptions.GetLimitWarnings())
        {
            app.Logger.LogWarning("{Warning}", warning);
        }

        app.UseMarsDefaults();

        app.MapHub<SoundRequestHub>("/hubs/soundrequest");
        app.MapControllers();

        app.MapGrpcService<MARS.SoundRequest.Api.Grpc.SoundRequestControlGrpcService>()
            .RequireAuthorization(ServiceAuthExtensionsConstants.PolicyName);
        app.MapGet("/", () => "MARS.SoundRequest is running");

        // Миграции применяются ДО старта хоста: иначе фоновые сервисы успевают
        // обратиться к ещё не созданным таблицам (42P01).
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
