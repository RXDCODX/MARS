using System;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Http;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Api.Endpoints;
using MARS.Twitch.Application.Configuration;
using MARS.Twitch.Application.Services;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.AutoHello;
using MARS.Twitch.Infrastructure.Services.AutoMessages;
using MARS.Twitch.Infrastructure.Services.BlackList;
using MARS.Twitch.Infrastructure.Services.ChannelRewards;
using MARS.Twitch.Infrastructure.Services.Chat;
using MARS.Twitch.Infrastructure.Services.Client;
using MARS.Twitch.Infrastructure.Services.Commands;
using MARS.Twitch.Infrastructure.Services.Connection;
using MARS.Twitch.Infrastructure.Services.Emotes;
using MARS.Twitch.Infrastructure.Services.EventSub;
using MARS.Twitch.Infrastructure.Services.HelloVideos;
using MARS.Twitch.Infrastructure.Services.Inbox;
using MARS.Twitch.Infrastructure.Services.Management;
using MARS.Twitch.Infrastructure.Services.MiniGamesStats;
using MARS.Twitch.Infrastructure.Services.Predictions;
using MARS.Twitch.Infrastructure.Services.PuntoSwitcher;
using MARS.Twitch.Infrastructure.Services.Rewards;
using MARS.Twitch.Infrastructure.Services.ServerStats;
using MARS.Twitch.Infrastructure.Services.StreamBotNotifications;
using MARS.Twitch.Infrastructure.Services.StreamManagement;
using MARS.Twitch.Infrastructure.Services.TekkenStreams;
using MARS.Twitch.Infrastructure.Services.TwitchFollowers;
using MARS.Twitch.Infrastructure.Services.UserSync;
using MARS.Twitch.Infrastructure.Services.Validation;
using MARS.Twitch.Infrastructure.Services.VoiceClips;
using MARS.Twitch.Infrastructure.Services.WeddingAnniversary;
using MARS.Twitch.Infrastructure.Services.YouTube;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TwitchLib.Api;
using TwitchLib.Api.Interfaces;
using TwitchLib.Client.Interfaces;
using TwitchLib.EventSub.Websockets;

namespace MARS.Twitch.Host;

public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.Twitch", "TwitchDb");
        builder.AddMarsGrpcHosting();
        builder.Services.AddMarsGrpcClient();
        builder.AddMarsWolverine(
            "MARS.Twitch",
            typeof(Program).Assembly,
            typeof(TwitchChatSendListener).Assembly
        );

        // Configuration
        builder.Services.Configure<TwitchConfiguration>(
            builder.Configuration.GetSection(TwitchConfigurationConstants.SectionName)
        );
        builder.Services.Configure<TwitchRewardsOptions>(
            builder.Configuration.GetSection(TwitchRewardsOptionsConstants.SectionName)
        );

        // DbContext
        builder.Services.AddMarsDbContext<TwitchDbContext>(
            builder.Configuration,
            "twitch",
            "TwitchDb"
        );

        // TwitchLib API
        builder.Services.AddSingleton<ITwitchAPI>(sp =>
        {
            var api = new TwitchAPI
            {
                Settings =
                {
                    ClientId = builder.Configuration["Twitch:ClientId"],
                    Secret = builder.Configuration["Twitch:Secret"],
                },
            };
            return api;
        });

        // Rate Limiter for Twitch API
        builder.Services.AddSingleton<TwitchApiRateLimiter>();

        // EventSub WebSocket client
        builder.Services.AddSingleton<EventSubWebsocketClient>();

        // Core services
        builder.Services.AddSingleton<TokenService>();
        builder.Services.AddSingleton<ITokenAvailabilityNotifier>(sp =>
            sp.GetRequiredService<TokenService>()
        );
        builder.Services.AddHostedService(sp => sp.GetRequiredService<TokenService>());
        // Время для интервала повторной просьбы авторизации: тесту нужен свой
        // ход часов, а ждать сутки в проверке нельзя.
        builder.Services.TryAddSingleton(TimeProvider.System);
        // Адрес обработчика кода авторизации — один на ссылку и на обмен кода:
        // синглтон, потому что он читается из конфигурации и адреса сервера.
        builder.Services.AddSingleton<TwitchAuthRedirectUriProvider>();
        // Просьба пройти авторизацию уходит в MARS.Telegram — он владеет ботом.
        // Своего клиента Telegram у сервиса нет намеренно: два клиента одного токена
        // означали бы двух владельцев прав и переменные бота в двух блоках compose.
        builder.Services.AddSingleton<ITwitchAuthNotifier, TelegramAuthNotifier>();
        builder.Services.AddSingleton<ITelegramRewardNotifier, TelegramRewardNotifier>();
        // Обе службы stateless: БД идёт через IDbContextFactory (синглтон), а
        // состояния у них нет. Scoped здесь означал бы captive-зависимость в
        // синглтонах FollowerDbService, LeaderboardService и у фоновых служб —
        // в Development такую сборку роняет ValidateScopes.
        builder.Services.AddSingleton<TwitchUserInfoService>();
        builder.Services.AddSingleton<ITwitchUserEnsureService, TwitchUserEnsureService>();

        // Connection manager + диагностика живости чата.
        builder.Services.AddSingleton<TwitchChatLivenessState>();
        builder.Services.AddSingleton<ITwitchChatLivenessState>(sp =>
            sp.GetRequiredService<TwitchChatLivenessState>()
        );
        builder.Services.AddSingleton<TwitchConnectionManager>();
        builder.Services.AddSingleton<ITwitchConnectionState>(sp =>
            sp.GetRequiredService<TwitchConnectionManager>()
        );
        builder.Services.AddSingleton<ITwitchChatRecovery>(sp =>
            sp.GetRequiredService<TwitchConnectionManager>()
        );

        // Twitch client exposed through the connection manager
        builder.Services.AddSingleton<ITwitchClient>(sp =>
            sp.GetRequiredService<TwitchConnectionManager>().Client
        );

        // Монитор подписывается на события прокси-клиента раньше, чем менеджер
        // начинает подключение: иначе первый USERSTATE входа в канал пройдёт мимо
        // и проверка канала не увидит готовность. Порядок AddHostedService здесь
        // задаёт порядок StartAsync.
        builder.Services.AddSingleton<TwitchChatLivenessMonitor>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<TwitchChatLivenessMonitor>());
        builder.Services.AddHostedService(sp => sp.GetRequiredService<TwitchConnectionManager>());

        // Публикатор событий чата: ChatEventMessageEvent / RewardInputChatMessageEvent /
        // ChatMessageDeletedEvent. Потерян в ветке микросервисов — без него
        // ChatHorizontal/ChatVertical/NewMessage и DeleteMessage молчат.
        builder.Services.AddSingleton<TwitchMessagesPublisher>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<TwitchMessagesPublisher>());

        // Пересылка команд (!...) в MARS.Commands через CommandExecuteRequestedEvent.
        // Потеряна в ветке микросервисов — без неё команды из Twitch не выполняются.
        builder.Services.AddSingleton<TwitchCommandForwarderService>();
        builder.Services.AddHostedService(sp =>
            sp.GetRequiredService<TwitchCommandForwarderService>()
        );

        // Validation
        builder.Services.AddSingleton<
            ITwitchEventValidationService,
            TwitchEventValidationService
        >();

        // EventSub
        builder.Services.AddSingleton<EventSubService>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<EventSubService>());

        // Сырые фреймы EventSub: публикуются в шину как EventSubRawEvent, откуда
        // MARS.Alerts (TwitchEventSubListener) рассылает их в оверлеи. Ветка
        // микросервисов потеряла регистрацию — без неё raid/online/offline/
        // moderator/vip/follow/redemption никогда не доходят до оверлеев.
        builder.Services.AddSingleton<EventSubRawForwarder>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<EventSubRawForwarder>());

        // BlackList
        builder.Services.AddHostedService<TwitchBlackListService>();

        // UserSync
        builder.Services.AddHostedService<TwitchUserSyncService>();

        // AutoMessages
        builder.Services.AddScoped<IAutoMessagesService, AutoMessagesService>();
        builder.Services.AddHostedService<AutoMessagesHandler>();

        // PuntoSwitcher
        builder.Services.AddSingleton<IPuntoSwitcherService, PuntoSwitcherService>();
        builder.Services.AddHostedService(sp =>
            (PuntoSwitcherService)sp.GetRequiredService<IPuntoSwitcherService>()
        );

        // ChannelRewards
        builder.Services.AddSingleton<ChannelRewardsService>();
        builder.Services.AddSingleton<IChannelRewardsService>(sp =>
            sp.GetRequiredService<ChannelRewardsService>()
        );
        builder.Services.AddSingleton<ChannelRewardsManager>();

        // Снимок текущего прогноза Channel Points для оверлея.
        builder.Services.AddSingleton<ITwitchPredictionsApi, TwitchLibPredictionsApi>();

        // Мост к MARS.Alerts: определения наград + планировочная активность (через gRPC).

        // Периодическая синхронизация локальных записей наград с Twitch.
        builder.Services.AddSingleton<ChannelRewardsSyncService>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<ChannelRewardsSyncService>());
        // MiniGamesManager обслуживает игровую статистику и фоновые игры; REST-контроллер
        // внутренних команд удалён, stop-команда пока возвращает NotImplemented.
        builder.Services.AddSingleton<MiniGamesManager>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<MiniGamesManager>());

        // WeddingAnniversary. Служба без состояния (фабрика DbContext + gRPC),
        // поэтому singleton: снимок статистики тоже singleton и не может
        // зависеть от scoped-службы.
        builder.Services.AddSingleton<WeddingAnniversaryService>();

        // AudioController: общий HTTP-клиент (health + mute/unmute).
        builder.Services.AddMarsAudioControllerClient(builder.Configuration);

        // StreamBotNotifications
        builder.Services.AddHostedService<TwitchStreamStartupNotifications>();

        // YouTubeResolver
        builder.Services.AddYtDlpYouTube();
        builder.Services.AddSingleton<YouTubeResolver>();

        // Статистика сервера: снимок с фоновым прогревом, чтобы страница не
        // ждала health-check'ов AudioController, TTS и Discord.
        builder.Services.AddHttpClient("discord-status");
        builder.Services.AddSingleton<IDiscordStatusClient, DiscordStatusClient>();
        builder.Services.AddSingleton<IServerStatsSnapshotService, ServerStatsSnapshotService>();
        builder.Services.AddHostedService<ServerStatsWarmupService>();

        // Единственный издатель reward-событий (RewardRedeemedEvent) из настоящего
        // EventSub channel.channel_points_custom_reward_redemption.add. Потерян в
        // ветке микросервисов — без него ~33 обработчика наград в MARS.Alerts
        // получали пустой поток (блокер №4 аудита PR). Ранее ложный комментарий
        // утверждал, что он «работает через Wolverine-лисенер автоматически» —
        // это не так: это IHostedService, шина его не находит.
        builder.Services.AddSingleton<RewardRedemptionPublisher>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<RewardRedemptionPublisher>());
        // AutoHello: бизнес-логика в MARS.WaifuGacha, здесь — тонкий клиент
        // Тонкий клиент без состояния, а AutoHello — фоновая служба (синглтон).
        // Scoped означал бы captive-зависимость и падение ValidateScopes.
        builder.Services.AddSingleton<IAutoHelloService, AutoHelloClient>();
        builder.Services.AddHostedService<AutoHello>();

        // IMessageBus у Wolverine зарегистрирован как Scoped, поэтому notifier
        // также Scoped. HelloVideoWorker получает его через IServiceScopeFactory
        // отдельно для каждой отправки алерта.
        builder.Services.AddScoped<IHelloVideoNotifier, HelloVideoNotifier>();
        // Воркер нужен в двух ролях: как фоновая служба и как объект для
        // gRPC-метода TestHelloVideo. AddHostedService<T> регистрирует только
        // IHostedService, поэтому без отдельного singleton-а параметр
        // TwitchControlGrpcService всегда был null и команда hellovideo
        // отвечала «Не удалось сгенерировать видео».
        builder.Services.AddSingleton<HelloVideoWorker>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<HelloVideoWorker>());

        // Викторина: локальный файл вопросов
        builder.Services.AddSingleton<ITwitchTrivia, TwitchTriviaService>();

        // Таблица лидеров мини-игр
        builder.Services.AddSingleton<ILeaderboardService, LeaderboardService>();

        // Имя супруга по TwitchId — из MARS.WaifuGacha
        builder.Services.AddScoped<IWaifuLookupService, WaifuGachaLookupClient>();

        // Каталог эмодзи: 7TV, BTTV, FFZ, Twitch (PostgreSQL + Redis + REST).
        builder.Services.AddEmoteCatalog();

        // Возврат ожидающих погашений: Helix-адаптер и обход управляемых наград.
        builder.Services.AddSingleton<ITwitchRedemptionApi, TwitchLibRedemptionApi>();
        builder.Services.AddSingleton<PendingRedemptionRefunder>();

        // Голосовые клипы: настройки/история в БД, кулдаун и создание клипа на Twitch.
        builder.Services.AddHttpClient(VoiceClipConstants.HttpClientName);
        builder.Services.AddSingleton<ITwitchClipsApi, TwitchClipsApi>();
        builder.Services.AddSingleton<IVoiceClipNotificationSender, VoiceClipNotificationSender>();
        builder.Services.AddSingleton<IVoiceClipsService, VoiceClipsService>();
        builder.Services.AddSingleton<VoiceClipNotificationProcessor>();
        builder.Services.AddHostedService<VoiceClipNotificationWorker>();

        // TwitchFollowers
        builder.Services.AddSingleton<FollowerDbService>();
        builder.Services.AddSingleton<TwitchViewersService>();
        builder.Services.AddSingleton<RxdcodxViewersService>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<RxdcodxViewersService>());
        builder.Services.AddSingleton<IRxdcodxViewersService>(sp =>
            sp.GetRequiredService<RxdcodxViewersService>()
        );

        // StreamManagement
        builder.Services.AddSingleton<TwitchStreamManagementService>();
        builder.Services.AddHostedService(sp =>
            sp.GetRequiredService<TwitchStreamManagementService>()
        );

        // Форвардер стримов Tekken в Discord (отдельный hosted-service).
        builder.Services.AddHostedService<TekkenStreamsDiscordForwarderService>();

        // Отправка сообщений в чат по заявкам других сервисов теперь обрабатывается
        // Wolverine-лисенером TwitchChatSendListener, регистрируемым автоматически.
        builder.Services.AddControllers();

        // Консоль администратора: стор входящих и его рекордер.
        builder.Services.AddSingleton<TwitchInboxStore>();
        builder.Services.AddHostedService<TwitchInboxRecorder>();

        // Информация о текущем пользователе Twitch нужна странице консоли.
        builder.Services.AddSingleton<TwitchUserInfoService>();

        var app = builder.Build();

        app.UseMarsDefaults();

        app.MapControllers();

        app.MapGrpcService<MARS.Twitch.Api.Grpc.TwitchControlGrpcService>()
            .RequireAuthorization(ServiceAuthExtensionsConstants.PolicyName);
        app.MapTwitchConsolePage();

        // Миграции применяются ДО старта хоста: иначе фоновые сервисы успевают
        // обратиться к ещё не созданным таблицам (42P01).
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
