using MARS.Alerts.Application;
using MARS.Alerts.Application.Ack;
using MARS.Alerts.Application.Alerts;
using MARS.Alerts.Application.RewardInput;
using MARS.Alerts.Application.TwitchMessages;
using MARS.Alerts.Application.TwitchMessages.TriggerWords;
using MARS.Alerts.Application.TwitchMessages.VoiceActivation;
using MARS.Alerts.Application.TwitchRewards;
using MARS.Alerts.Application.TwitchRewards._11_RandomMemReward.Services;
using MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;
using MARS.Alerts.Application.TwitchRewards.DependencyInjection;
using MARS.Alerts.Application.TwitchRewards.Listeners;
using MARS.Alerts.Application.TwitchRewards.RewardInput;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Alerts.Application.VoiceActivation;
using MARS.Alerts.Infrastructure.Alerts;
using MARS.Alerts.Infrastructure.Audio;
using MARS.Alerts.Infrastructure.Overlay;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Models.Overlay.Ack;
using MARS.Alerts.Presentation.Overlay.Ack;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.Modules.Alerts.Application.Adhd;
using MARS.Modules.Alerts.Infrastructure.Postgres.Data;
using MARS.Modules.Alerts.Infrastructure.Postgres.Services;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Http;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Alerts.Api;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class Program
{
    public static WebApplication BuildAlertsApp(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.Alerts", "AlertsDb");
        builder.AddMarsGrpcHosting();
        builder.Services.AddMarsGrpcClient();

        // Отдельный OpenAPI-документ для SignalR-хаба оверлея.
        // Класс переименован в AlertsHub, но внешний маршрут остаётся /hubs/overlay.
        builder.AddMarsHubsSwagger(
            "MARS.Alerts",
            typeof(AlertsHub).Assembly,
            typeof(IAlertsHub).Assembly
        );
        builder.AddMarsWolverine(
            "MARS.Alerts",
            typeof(Program).Assembly,
            typeof(TwitchMessagesListener).Assembly,
            typeof(AllRefundRedemptionListener).Assembly,
            typeof(RewardAlertListener).Assembly,
            typeof(RewardInputMessageListener).Assembly
        );

        builder.Services.AddMarsDbContext<AlertsDbContext>(
            builder.Configuration,
            "alerts",
            "AlertsDb"
        );

        builder.Services.AddMarsSignalR();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IAckOutcomePublisher, WolverineAckOutcomePublisher>();
        builder.Services.AddSingleton<IAckTracker, AckTracker>();

        // MARS.Alerts — владелец оверлея: хаб обслуживает браузер через :8080.
        // Широковещателя в памяти у сервиса нет — события приходят из RabbitMQ
        // через Wolverine-лисенеры.
        builder.Services.AddHttpClient();
        builder.Services.AddMarsAudioControllerClient(builder.Configuration);
        builder.Services.AddControllers();

        // Координатор одновременного глушения звука: микшер приложений
        // (AudioController на хосте), TTS и плеер SoundRequest.
        builder.Services.AddSingleton<SoundMuteCoordinator>();
        builder.Services.AddSingleton<ISoundMuteCoordinator>(sp =>
            sp.GetRequiredService<SoundMuteCoordinator>()
        );
        // Триггерные алерты: список алертов читает владелец — MARS.MediaStorage.
        builder.Services.AddSingleton<IEnabledAlertSource, MediaStorageEnabledAlertSource>();

        // Раскладка ADHD-экрана. Настройка принадлежит этому сервису: хаб
        // оверлея сохраняет её и отдаёт подключившимся, поэтому читать и менять
        // её может только MARS.Alerts, где живёт база. Сервис stateless
        // (контекст создаётся фабрикой на вызов), а хаб живёт всё время
        // подключения — регистрация синглтоном.
        builder.Services.AddSingleton<IAdhdLayoutService, AdhdLayoutService>();

        // Поиск постов booru для награды RANDOM ART. Клиент общий с
        // MARS.Telegram, регистрируется в MARS.Shared и сам берёт адрес и ключ

        // Shared Twitch reward dependencies
        builder.Services.AddSingleton<
            ITwitchEventValidationService,
            TwitchEventValidationService
        >();
        builder.Services.AddSingleton<RickRollerService>();
        // MikuMondayTracksService удалён: логика теперь в MARS.WaifuGacha,
        // куда Alerts обращается через IMarsGrpcClient.WaifuGacha.

        // Эмодзи-рулетка: одна игра за раз через очередь, персональный кулдаун,
        // кэш каталога эмодзи и обработчик одного хода. Очередь регистрируется
        // ДО обработчиков наград: hosted-сервисы останавливаются в обратном
        // порядке, и очередь должна остановиться последней, чтобы успеть
        // вернуть баллы за несыгранные активации.
        builder.Services.AddSingleton<EmojiRouletteCooldowns>();
        builder.Services.AddSingleton<IEmojiCatalogCache, EmojiCatalogCache>();
        builder.Services.AddSingleton<EmojiRouletteOutcomePicker>();
        builder.Services.AddSingleton(Random.Shared);
        builder.Services.AddSingleton<IEmojiRouletteTurnProcessor, EmojiRouletteTurnProcessor>();
        builder.Services.AddSingleton<EmojiRouletteQueue>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<EmojiRouletteQueue>());

        // Все награды наследуются от RewardHandlerBase. Менеджер получает события
        // погашения, обычного чата, reward-input и EventSub; общие Twitch-события
        // рассылаются подписчикам RewardHandlerBase. Каждый обработчик регистрируется один раз.
        builder.Services.AddMarsRewardHandlers();
        builder.Services.AddSingleton<IRewardEventManager, RewardEventManager>();

        // Потребители RabbitMQ теперь являются Wolverine-лисенерами и
        // обнаруживаются автоматически через AddMarsWolverine. Отдельная
        // регистрация AddHostedService не требуется.
        builder.Services.AddSingleton<TriggerWordAlertDispatcher>();
        builder.Services.AddSingleton<RewardBoundAlertDispatcher>();
        builder.Services.AddSingleton<
            IVoiceActivationSettingsService,
            VoiceActivationSettingsService
        >();
        builder.Services.AddSingleton<IStreamerProfileSource, TwitchStreamerProfileSource>();
        builder.Services.AddSingleton<VoiceTriggerActivationService>();
        builder.Services.AddSingleton<VoiceTriggerAlertDispatcher>();
        builder.Services.AddSingleton<AllRefundState>();

        // Meme workers
        builder.Services.AddHostedService<RandomMemeWorker>();

        // Worker365 и Config365 переехали в отдельный сервис MARS.Videos365
        // вместе с собственной базой mars_videos365. Здесь конвейера больше
        // нет: он публикует видео и хранит множество «уже опубликовано», а не
        // показывает алерты.

        var app = builder.Build();

        app.UseMarsDefaults();

        // Хаб оверлея. Путь совпадает с тем, что проксирует Gateway.
        app.MapHub<AlertsHub>("/hubs/overlay");
        app.MapControllers();

        app.MapGrpcService<MARS.Alerts.Api.Grpc.AlertsControlGrpcService>()
            .RequireAuthorization(ServiceAuthExtensionsConstants.PolicyName);
        app.MapGet("/", () => "MARS.Alerts is running");

        // Миграции применяются ДО старта хоста: иначе фоновые сервисы успевают
        // обратиться к ещё не созданным таблицам (42P01).

        return app;
    }

    private static async Task Main(string[] args)
    {
        var app = BuildAlertsApp(args);

        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
