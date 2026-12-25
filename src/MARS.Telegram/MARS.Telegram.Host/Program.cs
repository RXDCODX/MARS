using System.Diagnostics.CodeAnalysis;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Constants.Telegram;
using MARS.Shared.Contracts.Alerts;
using MARS.Telegram.Api.Rest.Extensions;
using MARS.Telegram.Application.Booru;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Logging;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Host.Services;
using MARS.Telegram.Host.Services.BotApi;
using MARS.Telegram.Infrastructure.GooglePhotos.Api;
using MARS.Telegram.Infrastructure.GooglePhotos.Auth;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using MARS.Telegram.Infrastructure.MTProto.GooglePhotos;
using MARS.Telegram.Infrastructure.MTProto.LinkRules;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;
using MARS.Telegram.Infrastructure.MTProto.PyroAlerts;
using MARS.Telegram.Infrastructure.MTProto.Services;
using MARS.Telegram.Infrastructure.MTProto.WTelegram;
using MARS.Telegram.Infrastructure.Postgres.Data;
using MARS.Telegram.Infrastructure.Postgres.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Host;

[ExcludeFromCodeCoverage]
public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.Telegram", "ChatDb");
        builder.AddMarsGrpcHosting();
        builder.Services.AddMarsGrpcClient();
        builder.AddMarsWolverine(
            "MARS.Telegram",
            typeof(Program).Assembly,
            typeof(RandomMemRequested).Assembly
        );

        // Configuration
        builder.Services.Configure<TelegramConfiguration>(
            builder.Configuration.GetSection(TelegramConfiguration.TelegramSection)
        );
        builder.Services.Configure<TelegramConnectionOptions>(
            builder.Configuration.GetSection(TelegramConnectionOptionsConstants.SectionName)
        );
        builder.Services.Configure<GooglePhotosConfiguration>(
            builder.Configuration.GetSection(GooglePhotosConfigurationConstants.SectionName)
        );

        // Database
        builder.Services.AddMarsDbContext<ChatDbContext>(builder.Configuration, "chat", "ChatDb");

        // HTTP client
        builder.Services.AddHttpClient();
        builder.Services.AddMediaArtifactDownloader();
        builder.Services.AddHttpClient<AlertmanagerAlertsClient>(
            (sp, client) =>
            {
                var alertmanagerUrl = sp.GetRequiredService<
                    IOptions<TelegramConfiguration>
                >().Value.AlertmanagerUrl;
                client.BaseAddress = new Uri(alertmanagerUrl.TrimEnd('/') + "/");
                client.Timeout = TimeSpan.FromSeconds(30);
            }
        );

        // Бот заходит по MTProto: прямой доступ к api.telegram.org с машины
        // владельца закрыт, поэтому клиент идёт через локальный прокси, а токен
        // бота авторизует его внутри протокола. Bot API нужен только для меню
        // команд: setMyCommands — единственный способ опубликовать его, а запрос
        // уходит через тот же HTTP-прокси (Telegram__ProxyMode=Http).
        builder.Services.AddSingleton<TelegramBotApiClient>();
        builder.Services.AddSingleton<
            ITelegramCommandMenuPublisher,
            TelegramCommandMenuPublisher
        >();
        builder
            .Services.AddHttpClient(TelegramBotApiClientConstants.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(sp =>
                TelegramBotApiHttpHandler.Create(
                    sp.GetRequiredService<IOptions<TelegramConfiguration>>().Value
                )
            );

        // Services
        builder.Services.AddScoped<ITelegramusService, TelegramGooglePhotosService>();
        builder.Services.AddSingleton<WTelegramClientService>();
        builder.Services.AddSingleton<IWTelegramClientService>(sp =>
            sp.GetRequiredService<WTelegramClientService>()
        );
        builder.Services.AddSingleton<IWTelegramChannelClientProvider>(sp =>
            sp.GetRequiredService<WTelegramClientService>()
        );
        // Клиент WTelegram для бота и пользовательского аккаунта: учётные данные
        // приложения, прокси и сессия в БД. Один на весь сервис — вход дорогой, а
        // два клиента на один аккаунт Telegram расходятся по сессиям.
        builder.Services.AddSingleton<IWTelegramClientFactory, WTelegramClientFactory>();

        // Владелец пользовательского подключения: цикл входа, повторы, проба
        // живости и событие смены клиента. Потребители (пересылка, RandomMem)
        // подписываются на него, а не входят сами.
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddHostedService(sp => sp.GetRequiredService<WTelegramClientService>());
        builder.Services.AddHostedService<TelegramLogAlertDigestService>();

        // Бот: сессия с входом и приёмом обновлений, отправитель сообщений.
        // Регистрируются всегда: без токена вход не состоится, но об этом должна
        // сказать служба, а не DI-контейнер сообщением «Unable to resolve service».
        builder.Services.AddSingleton<TelegramBotSession>();
        builder.Services.AddSingleton<ITelegramBotSession>(sp =>
            sp.GetRequiredService<TelegramBotSession>()
        );
        // Цикл входа стартует вместе с хостом: бот онлайн и без трафика. Иначе
        // обрыв транспорта замечает лишь тот, кто первым попробует отправить
        // сообщение, — а входящие к этому моменту уже не приходят.
        builder.Services.AddHostedService(sp => sp.GetRequiredService<TelegramBotSession>());
        builder.Services.AddSingleton<ITelegramBotStatusService, TelegramBotStatusService>();
        builder.Services.AddSingleton<ITelegramWhitelistService, TelegramWhitelistService>();
        builder.Services.AddSingleton<TelegramPeerResolver>();
        builder.Services.AddSingleton<TelegramPeerRegistry>();
        builder.Services.AddScoped<ITelegramChatCatalog, TelegramChatCatalog>();
        builder.Services.AddSingleton<ITelegramChatReadStateStore, TelegramChatReadStateStore>();
        builder.Services.AddSingleton<ITelegramMessageSender, MTProtoMessageSender>();
        builder.Services.AddSingleton<ITelegramMediaSender, MTProtoMediaSender>();

        // Обработчики входящих сообщений. Каждый зарегистрирован и как
        // самостоятельная служба, и как обработчик: список один на всех, иначе он
        // оказался бы пустым и ни одного сообщения никто бы не увидел.
        builder.Services.AddSingleton<TelegramInboxStore>();
        builder.Services.AddSingleton<TelegramInboxRecorder>();
        builder.Services.AddSingleton<ITelegramIncomingHandler>(sp =>
            sp.GetRequiredService<TelegramInboxRecorder>()
        );
        builder.Services.AddSingleton<TelegramClipboardCopyService>();
        builder.Services.AddSingleton<ITelegramClipboardCopyService>(sp =>
            sp.GetRequiredService<TelegramClipboardCopyService>()
        );
        builder.Services.AddSingleton<ITelegramIncomingHandler>(sp =>
            sp.GetRequiredService<TelegramClipboardCopyService>()
        );

        builder.Services.AddScoped<ITelegramUserQueryService, TelegramUserQueryService>();
        builder.Services.AddScoped<IGooglePhotosAuthService, GooglePhotosAuthService>();
        builder.Services.AddScoped<GooglePhotosApiClient>();
        builder.Services.AddScoped<ITelegramusService, TelegramGooglePhotosService>();
        builder.Services.AddScoped<ITelegramIncomingHandler>(sp =>
            sp.GetRequiredService<ITelegramusService>()
        );

        builder.Services.AddSingleton<TelegramCommandForwarder>();
        builder.Services.AddSingleton<ITelegramIncomingHandler>(sp =>
            sp.GetRequiredService<TelegramCommandForwarder>()
        );

        // Пересылка сообщений из приватных каналов: тоже MTProto, через
        // пользовательский клиент, а не через ботский опрос.
        builder.Services.AddHostedService<TelegramChannelsResenderService>();
        // Метрика состояния бота и запись переходов подключения. Стартует после
        // сессии бота: подписка на событие должна застать уже начатый цикл.
        builder.Services.AddHostedService<TelegramBotMetricsPublisher>();
        builder.Services.AddHostedService<TelegramCommandMenuSyncHostedService>();

        // Случайные мемы из каналов: юзер-клиент (MTProto) + доставка
        // медиа в MARS.MediaStorage и событие оверлея через Wolverine.
        // Загрузчик остаётся здесь: это мост к gRPC MARS.MediaStorage, а не
        // часть messaging-адаптеров, которые регистрирует extension ниже.
        builder.Services.AddSingleton<IMemoryMediaUploader, MediaStorageMemoryUploader>();

        // PyroAlerts: медиа из секретного донатного чата и лички его участников.
        builder.Services.AddSingleton<PyroAlertsRateLimiter>();
        builder.Services.AddSingleton<PyroAlertsChatState>();
        builder.Services.AddSingleton<PyroAlertsAccessService>();
        builder.Services.AddSingleton<PyroAlertsMediaFactory>();
        builder.Services.AddSingleton<IPyroAlertPublisher, PyroAlertPublisher>();
        builder.Services.AddSingleton<PyroAlertsMessageHandler>();
        builder.Services.AddSingleton<ITelegramIncomingHandler>(sp =>
            sp.GetRequiredService<PyroAlertsMessageHandler>()
        );
        builder.Services.AddSingleton<
            ITelegramChatMembershipHandler,
            PyroAlertsMembershipEventHandler
        >();
        builder.Services.AddHostedService<PyroAlertsMembershipSyncService>();

        // Автопостинг booru: выборка постов, дедупликация и сверка расписания.
        // Клиент matoi удалён вместе с наградой RANDOM ART; автопостинг в этом
        // сервисе не реализован (таблицы есть, публикаторов нет).
        builder.Services.AddSingleton<IDeduplicationService, DeduplicationService>();

        // Правила замены ссылок: снимок из MARS.Settings по gRPC с TTL-кэшем и
        // обработчик, который публикует исправленные ссылки в чат. Регистрация
        // последней: удаление исходного сообщения не должно опережать остальные
        // обработчики, которым нужен сам текст.
        builder.Services.AddSingleton<ILinkRuleProvider, GrpcLinkRuleProvider>();
        builder.Services.AddSingleton<TelegramLinkRuleReplacer>();
        builder.Services.AddSingleton<ITelegramIncomingHandler>(sp =>
            sp.GetRequiredService<TelegramLinkRuleReplacer>()
        );

        // gRPC-адаптеры владеют межсервисной доставкой; Application-порты
        // остаются единственной реализацией отправки и лимитирования. Регистрации
        // живут в extension: их собирает и прод-хост, и тест контейнера.
        // Один экземпляр TelegramRandomMemService — и фоновая служба, и
        // IRandomMemService для gRPC (см. комментарий в extension).
        builder.Services.AddTelegramMessagingServices();

        // REST-адаптер публикует HTTP-контроллеры и страницу авторизации WTelegram.
        builder.Services.AddTelegramRestApi();

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapTelegramRestApi();

        app.MapGrpcService<MARS.Telegram.Api.Rest.Grpc.TelegramAdminGrpcService>()
            .RequireAuthorization(ServiceAuthExtensionsConstants.PolicyName);
        app.MapGrpcService<MARS.Telegram.Api.Rest.Grpc.TelegramMessageGrpcService>()
            .RequireAuthorization(ServiceAuthExtensionsConstants.PolicyName);

        // Миграции применяются ДО старта хоста: иначе фоновые сервисы успевают
        // обратиться к ещё не созданным таблицам (42P01).
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
