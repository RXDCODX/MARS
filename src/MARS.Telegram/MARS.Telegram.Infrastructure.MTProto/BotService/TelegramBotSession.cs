using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Constants.Telegram;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Application.PyroAlerts;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.MTProto.Services;
using MARS.Telegram.Infrastructure.MTProto.WTelegram;
using MARS.Telegram.Infrastructure.Postgres.Data;
using MARS.Telegram.Infrastructure.Postgres.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TL;

namespace MARS.Telegram.Infrastructure.MTProto.BotService;

/// <summary>
/// Бот на MTProto: вход, приём обновлений и пересылка их администраторам.
/// </summary>
/// <remarks>
/// <para>
/// Раньше обновления приходили опросом Bot API (<c>GetUpdates</c>), и вместе с
/// ними ушла возможность работать вовсе: прямой доступ к <c>api.telegram.org</c>
/// закрыт. Теперь сервис подписывается на поток обновлений MTProto и заходит в
/// Telegram через локальный прокси.
/// </para>
/// <para>
/// Экземпляр один на сервис: два клиента одного бота расходятся по сессиям, и
/// обновления приходят каждому. Подключением владеет общий цикл
/// <see cref="TelegramConnectionOwner{TClient}"/>: он входит при старте, проверяет
/// живость и заменяет мёртвый клиент. Раньше вход был ленивым и единственным —
/// после первого обрыва транспорта бот молчал до перезапуска службы.
/// </para>
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class TelegramBotSession : ITelegramBotSession, IHostedService, IDisposable
{
    private const string NotConfiguredMessage =
        "Бот не настроен: задайте Telegram__BotToken (или TELEGRAM_BOT_TOKEN в файле окружения).";

    /// <summary>
    /// Признаки того, что повтор входа бессмысленен без действия человека: токен
    /// неверен, сессия отозвана или бот удалён. Совпадают по смыслу с маркерами
    /// пользовательского клиента, но у бота свой набор: кода подтверждения у него нет.
    /// </summary>
    private static readonly string[] AuthorizationMarkers =
    [
        "ACCESS_TOKEN_",
        "AUTH_KEY_",
        "SESSION_REVOKED",
        "SESSION_EXPIRED",
        "USER_DEACTIVATED",
    ];

    private readonly IWTelegramClientFactory _factory;
    private readonly IOptions<TelegramConfiguration> _options;
    private readonly IOptions<TelegramConnectionOptions> _connectionOptions;
    private readonly IServiceProvider _serviceProvider;
    private readonly IDbContextFactory<ChatDbContext> _dbContextFactory;
    private readonly TelegramPeerResolver _peerResolver;
    private readonly TelegramPeerRegistry _peerRegistry;
    private readonly ITelegramChatReadStateStore _readStateStore;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TelegramBotSession> _logger;
    private readonly TelegramConnectionOwner<IWTelegramBotClient> _owner;
    private readonly WTelegramBotConnection _connection;
    private readonly TelegramUpdateQueue _updates;
    private readonly TelegramUpdatesStateSaver _saver;
    private readonly SemaphoreSlim _peerFlushLock = new(1, 1);
    private readonly Lock _readStateLock = new();

    private TelegramPeerCollector? _peerCollector;
    private global::WTelegram.UpdateManager? _updateManager;
    private Dictionary<long, global::WTelegram.UpdateManager.MBoxState>? _updatesState;
    private IReadOnlyDictionary<long, int> _readState = new Dictionary<long, int>();
    private long? _botUserId;
    private string? _botUsername;
    private bool _started;

    public TelegramBotSession(
        IWTelegramClientFactory factory,
        IOptions<TelegramConfiguration> options,
        IOptions<TelegramConnectionOptions> connectionOptions,
        IServiceProvider serviceProvider,
        IDbContextFactory<ChatDbContext> dbContextFactory,
        TelegramPeerResolver peerResolver,
        TelegramPeerRegistry peerRegistry,
        ITelegramChatReadStateStore readStateStore,
        ILoggerFactory loggerFactory,
        TimeProvider timeProvider,
        ILogger<TelegramBotSession> logger
    )
    {
        _factory = factory;
        _options = options;
        _connectionOptions = connectionOptions;
        _serviceProvider = serviceProvider;
        _dbContextFactory = dbContextFactory;
        _peerResolver = peerResolver;
        _peerRegistry = peerRegistry;
        _readStateStore = readStateStore;
        _timeProvider = timeProvider;
        _logger = logger;

        _updates = new TelegramUpdateQueue(
            ProcessUpdateAsync,
            loggerFactory.CreateLogger<TelegramUpdateQueue>(),
            RequestStateSave
        );
        _saver = new TelegramUpdatesStateSaver(
            TimeSpan.FromSeconds(30),
            timeProvider,
            HasPendingUpdates,
            SerializeUpdatesState,
            PersistUpdatesStateAsync,
            FlushPeerCollectorAsync,
            loggerFactory.CreateLogger<TelegramUpdatesStateSaver>()
        );

        _owner = new TelegramConnectionOwner<IWTelegramBotClient>(
            loggerFactory.CreateLogger<TelegramConnectionOwner<IWTelegramBotClient>>(),
            connectionOptions,
            timeProvider,
            LoginAsBotAsync,
            IsAuthorizationError,
            (client, _) => client.Updates_GetState()
        );

        _connection = new WTelegramBotConnection(
            _owner,
            connectionOptions,
            loggerFactory.CreateLogger<WTelegramBotConnection>()
        );

        _owner.StateChanged += OnStateChanged;
    }

    /// <inheritdoc />
    public event Action<TelegramConnectionState>? StateChanged;

    /// <inheritdoc />
    public TelegramConnectionState State => _owner.State;

    /// <inheritdoc />
    public Exception? LastFailure => _owner.LastFailure;

    /// <inheritdoc />
    public TelegramBotSessionSnapshot? Snapshot =>
        new()
        {
            IsConnected = _owner.State == TelegramConnectionState.Connected,
            BotUserId = _botUserId,
            BotUsername = _botUsername,
            ErrorMessage = _owner.LastFailure?.Message,
        };

    /// <summary>Запускает цикл входа в Telegram. Без токена цикл не стартует.</summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Value.BotToken))
        {
            _logger.LogWarning(
                "Бот не запущен: Telegram__BotToken пуст. Подключение не будет установлено."
            );

            return Task.CompletedTask;
        }

        _updates.Start();
        _saver.Start();
        _started = true;
        _owner.Start();

        return Task.CompletedTask;
    }

    /// <summary>Останавливает цикл, сохраняя состояние потока обновлений.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (!_started)
        {
            return;
        }

        // Дожидаемся уже принятых обновлений, пока подключение ещё живо:
        // обработчикам нужен GetAsync, а состояние сохраняется только после
        // опустошения очереди.
        var drained = false;
        try
        {
            drained = await _updates.WaitIdleAsync(
                TimeSpan.FromSeconds(10),
                _timeProvider,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Остановка с истёкшим токеном всё равно закрывает очередь и владельца.
        }

        _updates.Complete();

        if (drained)
        {
            await SaveStateOnStopAsync();
        }

        await StopSaverAsync();

        if (!drained)
        {
            await FlushPeersOnStopAsync();
        }

        await _owner.StopAsync();
    }

    /// <inheritdoc />
    public async Task<ITelegramBotConnection> GetAsync(CancellationToken cancellationToken)
    {
        EnsureConfigured();

        await WaitForConnectionAsync(cancellationToken);

        return _connection;
    }

    /// <inheritdoc />
    public Task ReconnectAsync(CancellationToken cancellationToken)
    {
        EnsureConfigured();

        return _owner.ReconnectAsync(cancellationToken);
    }

    /// <summary>
    /// Вход бота. Вызывается циклом подключения на каждую попытку, поэтому
    /// состояние потока обновлений и метки прочтения читаются заново: после
    /// переподключения нужно догнать пропущенное с сохранённой точки.
    /// </summary>
    private async Task<IWTelegramBotClient> LoginAsBotAsync(CancellationToken cancellationToken)
    {
        var token = _options.Value.BotToken;

        if (string.IsNullOrWhiteSpace(token))
        {
            throw new BotNotConfiguredException(NotConfiguredMessage);
        }

        // Метки «прочитано» и состояние потока обновлений грузим до входа:
        // UpdateManager нужно передать состояние при подключении, а поставщики
        // хешей — до первого обновления.
        await ReloadReadStateAsync(cancellationToken);
        _updatesState = await LoadUpdatesStateAsync(cancellationToken);

        var client = await _factory.LoginAsBotAsync(token, cancellationToken, Configure);

        _botUserId = client.User?.ID;
        _botUsername = client.User?.ActiveUsernames is null
            ? null
            : string.Join(", ", client.User.ActiveUsernames);

        _logger.LogInformation("Бот авторизован, обновления принимаются");

        await CollectDialogsAsync(client, cancellationToken);

        return new WTelegramBotClient(client);
    }

    /// <summary>
    /// Перечисляет диалоги бота при входе и сразу выгружает чаты в реестр:
    /// без этого каталог чатов правил замены остаётся пустым до первого
    /// входящего сообщения.
    /// </summary>
    private async Task CollectDialogsAsync(
        WTelegramClient client,
        CancellationToken cancellationToken
    )
    {
        var collector = Volatile.Read(ref _peerCollector);
        if (collector is null)
        {
            return;
        }

        try
        {
            var dialogs = await client.Messages_GetAllDialogs();
            await ImportDialogsAsync(collector, dialogs, cancellationToken);
        }
        catch (Exception e)
        {
            // Список диалогов нужен панели, но не должен ронять вход бота.
            _logger.LogWarning(e, "Не удалось получить список диалогов Telegram для реестра чатов");
        }
    }

    internal static async Task ImportDialogsAsync(
        TelegramPeerCollector collector,
        TL.Messages_Dialogs dialogs,
        CancellationToken cancellationToken
    )
    {
        if (dialogs.users is not null)
        {
            collector.Collect(dialogs.users.Values);
        }

        if (dialogs.chats is not null)
        {
            collector.Collect(dialogs.chats.Values);
        }

        await collector.FlushAsync(cancellationToken);
    }

    private async Task FlushPeerCollectorAsync(CancellationToken cancellationToken)
    {
        await _peerFlushLock.WaitAsync(cancellationToken);
        try
        {
            var collector = Volatile.Read(ref _peerCollector);
            if (collector is null)
            {
                return;
            }

            await collector.FlushAsync(cancellationToken);
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Не удалось выгрузить реестр пиров Telegram");
        }
        finally
        {
            _peerFlushLock.Release();
        }
    }

    private void Configure(WTelegramClient client)
    {
        // Переподключение заменяет коллектор: невыгруженные пиры старого
        // соединения иначе потерялись бы.
        FlushPeerCollectorAsync(CancellationToken.None).GetAwaiter().GetResult();

        var collector = new TelegramPeerCollector(_peerRegistry, _logger);
        Volatile.Write(ref _peerCollector, collector);

        var manager = client.WithUpdateManager(
            OnUpdateAsync,
            _updatesState,
            collector,
            reentrant: false
        );
        Volatile.Write(ref _updateManager, manager);

        _peerResolver.SetHashProviders(ResolveUserHash, ResolveChannelHash);

        _peerResolver.SetAsyncHashProviders(
            id => _peerRegistry.GetAccessHashAsync(id, CancellationToken.None),
            nativeId =>
            {
                var botApiId = -1_000_000_000_000L - nativeId;

                return _peerRegistry.GetAccessHashAsync(botApiId, CancellationToken.None);
            }
        );
    }

    /// <summary>
    /// Смена состояния подключения: просит сохранить точку догона в фоне и
    /// оповещает подписчиков (метрика, статус). Сохранение синхронное здесь
    /// нельзя: <c>UpdateManager.State</c> ждёт семафор менеджера, а цикл
    /// подключения не должен блокироваться на время обрыва.
    /// </summary>
    private void OnStateChanged(TelegramConnectionState state, IWTelegramBotClient? client)
    {
        if (state != TelegramConnectionState.Connected)
        {
            _saver.RequestForceSave();
        }

        StateChanged?.Invoke(state);
    }

    /// <summary>
    /// Ждёт подключения не дольше отведённого времени: без предела обработчик
    /// входящего сообщения висел бы вечно, а очередь обновлений стояла.
    /// </summary>
    private async Task<IWTelegramBotClient> WaitForConnectionAsync(
        CancellationToken cancellationToken
    )
    {
        var seconds = _connectionOptions.Value.CallTimeoutSeconds;

        if (seconds <= 0)
        {
            return await _owner.WaitForClientAsync(cancellationToken);
        }

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(seconds),
            _timeProvider
        );
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeout.Token
        );

        try
        {
            return await _owner.WaitForClientAsync(linked.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                "Подключение бота к Telegram не установлено за "
                    + $"{seconds} c (Telegram:Connection:CallTimeoutSeconds)."
            );
        }
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.Value.BotToken))
        {
            throw new InvalidOperationException(NotConfiguredMessage);
        }
    }

    private static bool IsAuthorizationError(Exception exception) =>
        exception is BotNotConfiguredException
        || AuthorizationMarkers.Any(marker =>
            exception.Message.Contains(marker, StringComparison.Ordinal)
        );

    /// <summary>
    /// Колбэк <c>UpdateManager</c>: только ставит обновление в очередь.
    /// Менеджер держит свой семафор, пока ждёт возврата этого метода, поэтому
    /// обработка и сохранение состояния идут в отдельных фоновых циклах.
    /// </summary>
    private Task OnUpdateAsync(TL.Update update) => _updates.EnqueueAsync(update);

    /// <summary>
    /// Разбор одного обновления в воркере очереди. Менеджер уже обеспечил
    /// правильный порядок и дедупликацию по <c>pts</c>; здесь остаётся разобрать
    /// сообщение, отфильтровать уже прочитанные (per-chat метка) и прогнать
    /// через обработчики.
    /// </summary>
    private async Task ProcessUpdateAsync(TL.Update update)
    {
        if (update is TL.UpdateBotInlineQuery inlineQuery)
        {
            await HandleInlineQueryAsync(inlineQuery);
            return;
        }

        TL.Message? message = null;
        var isChannelPost = false;

        if (update is TL.UpdateChannelParticipant participantUpdate)
        {
            await DispatchMembershipAsync(participantUpdate);
            return;
        }

        if (update is TL.UpdateNewMessage { message: TL.Message direct })
        {
            message = direct;
            isChannelPost = false;
        }
        else if (update is TL.UpdateNewChannelMessage { message: TL.Message posted })
        {
            message = posted;
            isChannelPost = true;
        }

        if (message is null)
        {
            return;
        }

        await HandleAsync(message, isChannelPost);
    }

    private async Task HandleInlineQueryAsync(TL.UpdateBotInlineQuery update)
    {
        if (update is null)
        {
            return;
        }

        try
        {
            var grpcClient = _serviceProvider.GetRequiredService<IMarsGrpcClient>();
            var isAdmin = _options.Value.AdminIds.Contains(update.user_id);
            var response = await grpcClient.CommandsCatalog.SearchInlineCommandsAsync(
                update.user_id.ToString(),
                isAdmin,
                Array.Empty<string>(),
                update.query ?? string.Empty,
                20,
                CancellationToken.None
            );

            var results = response
                .Results.Select(result => new TL.InputBotInlineResult
                {
                    id = result.Id,
                    type = "article",
                    title = result.Title,
                    description = result.Description,
                    send_message = new TL.InputBotInlineMessageText
                    {
                        message = result.CommandText,
                    },
                })
                .Cast<TL.InputBotInlineResultBase>()
                .ToArray();

            var client = await WaitForConnectionAsync(CancellationToken.None);

            await client.SetInlineResults(update.query_id, results, response.CacheTimeSeconds);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to answer Telegram inline query {QueryId}.",
                update.query_id
            );

            await TryAnswerEmptyInlineQueryAsync(update.query_id);
        }
    }

    /// <summary>
    /// Пустой ответ вместо ошибки: иначе у клиента остаётся крутящийся индикатор.
    /// Вторая неудача уже не имеет значения — её нечем показать.
    /// </summary>
    private async Task TryAnswerEmptyInlineQueryAsync(long queryId)
    {
        try
        {
            var client = await WaitForConnectionAsync(CancellationToken.None);

            await client.SetInlineResults(queryId, [], 0);
        }
        catch
        {
            // Вторичный сбой при пустом ответе игнорируется.
        }
    }

    /// <summary>
    /// Раздаёт изменение состава канала обработчикам. Ошибка одного не должна
    /// мешать остальным: у MTProto обновления не переспрашиваются.
    /// </summary>
    private async Task DispatchMembershipAsync(TL.UpdateChannelParticipant update)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();

        foreach (var handler in scope.ServiceProvider.GetServices<ITelegramChatMembershipHandler>())
        {
            try
            {
                await handler.HandleAsync(update, CancellationToken.None);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Ошибка обработчика членства Telegram");
            }
        }
    }

    private async Task HandleAsync(TL.Message message, bool isChannelPost)
    {
        var normalized = Normalize(message, isChannelPost);

        if (normalized is null)
        {
            return;
        }

        // Дедуп: если это сообщение (или более позднее) уже обработано —
        // пропускаем. Защищает от повторного выполнения команд при replay
        // пропущенных обновлений после сбоя.
        if (IsAlreadyRead(normalized.ChatId, normalized.MessageId))
        {
            return;
        }

        ITelegramBotConnection connection;

        try
        {
            connection = await GetAsync(CancellationToken.None);
        }
        catch (Exception e)
        {
            // Метку не ставим: после восстановления подключения сообщение будет
            // обработано повторно (at-least-once), а не потеряно.
            _logger.LogError(e, "Входящее сообщение пропущено: подключение бота недоступно");

            return;
        }

        await ResendToAdminsAsync(connection, normalized);

        // Обработчики берутся из области на каждое сообщение, а не живут в
        // синглтоне: часть из них работает с базой и HTTP, то есть живёт по
        // области. Область создаётся на сообщение — иначе либо сработал бы запрет
        // наScoped-в-синглтон, либо обработчики делили бы одно состояние.
        await using var scope = _serviceProvider.CreateAsyncScope();

        foreach (var handler in scope.ServiceProvider.GetServices<ITelegramIncomingHandler>())
        {
            try
            {
                await handler.HandleAsync(connection, normalized, CancellationToken.None);
            }
            catch (Exception e)
            {
                // Один обработчик не должен ронять доставку остальным: обновления
                // MTProto не переспрашиваются, сообщение будет потеряно целиком.
                _logger.LogError(e, "Ошибка обработчика входящего сообщения");
            }
        }

        // Метка ставится после прогона всех обработчиков: если процесс упадёт
        // раньше, сообщение будет обработано повторно (at-least-once), но не потеряно.
        var peerKind = normalized.Peer switch
        {
            TL.InputPeerUser => 0,
            TL.InputPeerChat => 1,
            TL.InputPeerChannel => 2,
            _ => 0,
        };

        try
        {
            await _readStateStore.MarkReadAsync(
                normalized.ChatId,
                peerKind,
                normalized.MessageId,
                DateTimeOffset.UtcNow,
                CancellationToken.None
            );
            RememberRead(normalized.ChatId, normalized.MessageId);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Не удалось сохранить метку прочитанного сообщения");
        }
    }

    /// <summary>
    /// Пересылка администраторам — то, ради чего бот и существует: администратор
    /// видит всё, что видит бот.
    /// </summary>
    private async Task ResendToAdminsAsync(
        ITelegramBotConnection connection,
        TelegramIncomingMessage message
    )
    {
        // Донатный чат читается ради алертов: пересылать каждое чужое медиа в
        // личку администраторам нельзя, это превращало бы бота в спам-канал.
        if (PyroAlertsChatId.Matches(_options.Value.PyroAlertsChatId, message.ChatId))
        {
            return;
        }

        var admins = _options.Value.AdminIds;

        if (admins.Length == 0)
        {
            _logger.LogWarning(
                "Входящее сообщение не переслано: список администраторов пуст (Telegram__AdminIds__0)"
            );
            return;
        }

        foreach (var adminId in admins)
        {
            try
            {
                // Адресат берётся из сообщения, а не строится по числу: чат,
                // группа и канал — это разные InputPeer, и по идентификатору их
                // не различить.
                var adminPeer = await _peerResolver.ResolveAsync(
                    adminId,
                    connection,
                    CancellationToken.None
                );
                if (adminPeer is null)
                {
                    _logger.LogError(
                        "Входящее сообщение не переслано администратору {AdminId}: не удалось определить адресат",
                        adminId
                    );
                    continue;
                }

                await connection.ForwardAsync(message.Peer, message.MessageId, adminPeer);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Ошибка обработчика входящего сообщения");
            }
        }
    }

    /// <summary>
    /// Приводит сообщение MTProto к виду, в котором его видят обработчики.
    /// </summary>
    /// <remarks>
    /// Сообщение без текста, медиа и чата обрабатывать нечем: такие приходят
    /// служебными, и нормализованное сообщение было бы пустым.
    /// </remarks>
    public static TelegramIncomingMessage? Normalize(TL.Message message, bool isChannelPost)
    {
        TelegramIncomingMessage? result = null;

        if (InputPeerOf(message.peer_id) is { } peer)
        {
            var (photo, document) = Media(message);

            result = new TelegramIncomingMessage(
                peer.ID,
                peer,
                message.id,
                message.message ?? string.Empty,
                isChannelPost,
                message.grouped_id == 0 ? null : message.grouped_id,
                photo,
                document
            )
            {
                SenderUserId = SenderOf(message),
                ReplyToMessageId = ReplyOf(message),
                IsOutgoing = message.flags.HasFlag(TL.Message.Flags.out_),
            };
        }

        return result;
    }

    /// <summary>
    /// Автор сообщения. У анонимного администратора и поста от имени канала
    /// <c>from_id</c> указывает на чат — человека там нет.
    /// </summary>
    private static long? SenderOf(TL.Message message) =>
        message.from_id switch
        {
            PeerUser user => user.ID,
            PeerChannel => null,
            PeerChat => null,
            _ => message.peer_id is PeerUser privatePeer ? privatePeer.ID : null,
        };

    /// <summary>
    /// Идентификатор сообщения, на которое отвечает автор. Заголовок ответа
    /// бывает и у постов-обсуждений (<c>MessageReplyHeader</c>), и у историй —
    /// второй не относится к сообщению чата.
    /// </summary>
    private static int? ReplyOf(TL.Message message) =>
        message.reply_to is TL.MessageReplyHeader { reply_to_msg_id: > 0 } header
            ? header.reply_to_msg_id
            : null;

    /// <summary>
    /// Адресат в виде, в котором его ждёт протокол.
    /// </summary>
    /// <remarks>
    /// По одному идентификатору тип не восстановить: у пользователя, группы и
    /// канала он выглядит одинаково, а <c>InputPeer</c> у них разный. У бота
    /// <c>access_hash</c> не нужен — Telegram допускает нулевой.
    /// </remarks>
    public static InputPeer? InputPeerOf(Peer? peer) =>
        peer switch
        {
            PeerUser user => new InputPeerUser(user.ID, 0),
            PeerChat chat => new InputPeerChat(chat.ID),
            PeerChannel channel => new InputPeerChannel(channel.ID, 0),
            _ => null,
        };

    private async Task<Dictionary<
        long,
        global::WTelegram.UpdateManager.MBoxState
    >?> LoadUpdatesStateAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var context = await _dbContextFactory.CreateDbContextAsync(
                cancellationToken
            );
            var row = await context
                .TelegramRootState.AsNoTracking()
                .FirstOrDefaultAsync(
                    r => r.Name == TelegramRootStateKeys.WTelegramBotUpdatesState,
                    cancellationToken
                );

            if (row is null || string.IsNullOrWhiteSpace(row.Value))
            {
                return null;
            }

            return System.Text.Json.JsonSerializer.Deserialize<
                Dictionary<long, global::WTelegram.UpdateManager.MBoxState>
            >(row.Value);
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Не удалось загрузить состояние потока обновлений Telegram");
            return null;
        }
    }

    private long? ResolveUserHash(long userId)
    {
        var collector = Volatile.Read(ref _peerCollector);
        if (collector is null)
        {
            return null;
        }

        if (
            collector.Users.TryGetValue(userId, out var user)
            && !user.flags.HasFlag(TL.User.Flags.min)
            && user.access_hash != 0
        )
        {
            return user.access_hash;
        }

        return null;
    }

    private long? ResolveChannelHash(long nativeChannelId)
    {
        var collector = Volatile.Read(ref _peerCollector);
        if (collector is null)
        {
            return null;
        }

        if (
            collector.Chats.TryGetValue(nativeChannelId, out var chat)
            && chat is TL.Channel channel
            && !channel.flags.HasFlag(TL.Channel.Flags.min)
            && channel.access_hash != 0
        )
        {
            return channel.access_hash;
        }

        return null;
    }

    private void RequestStateSave() => _saver.RequestSave();

    private bool HasPendingUpdates() => _updates.Outstanding > 0;

    private string? SerializeUpdatesState()
    {
        var manager = Volatile.Read(ref _updateManager);
        return manager is null ? null : JsonSerializer.Serialize(manager.State);
    }

    private async Task PersistUpdatesStateAsync(string json, CancellationToken cancellationToken)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var row = await context.TelegramRootState.FirstOrDefaultAsync(
            r => r.Name == TelegramRootStateKeys.WTelegramBotUpdatesState,
            cancellationToken
        );

        if (row is null)
        {
            context.TelegramRootState.Add(
                new TelegramRootState
                {
                    Name = TelegramRootStateKeys.WTelegramBotUpdatesState,
                    Value = json,
                    Description = "Состояние потока обновлений MTProto бота (pts/qts/seq).",
                    TypeDescription = "JSON Dictionary<long, MBoxState>",
                }
            );
        }
        else
        {
            row.Value = json;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task ReloadReadStateAsync(CancellationToken cancellationToken)
    {
        var loaded = await _readStateStore.LoadAllAsync(cancellationToken);
        lock (_readStateLock)
        {
            var merged = new Dictionary<long, int>(loaded);
            foreach (var (chatId, messageId) in _readState)
            {
                merged[chatId] = Math.Max(merged.GetValueOrDefault(chatId), messageId);
            }

            _readState = merged;
        }
    }

    private bool IsAlreadyRead(long chatId, int messageId)
    {
        lock (_readStateLock)
        {
            return _readState.TryGetValue(chatId, out var lastRead) && messageId <= lastRead;
        }
    }

    private void RememberRead(long chatId, int messageId)
    {
        lock (_readStateLock)
        {
            var updated = new Dictionary<long, int>(_readState);
            updated.TryGetValue(chatId, out var previous);
            updated[chatId] = Math.Max(previous, messageId);
            _readState = updated;
        }
    }

    private async Task SaveStateOnStopAsync()
    {
        try
        {
            var saved = await _saver
                .ForceSaveAsync(CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(5), _timeProvider, CancellationToken.None);

            if (!saved)
            {
                _logger.LogWarning(
                    "Состояние потока обновлений Telegram не сохранено при остановке: очередь не пуста или запись не удалась"
                );
            }
        }
        catch (TimeoutException)
        {
            _logger.LogWarning(
                "Сохранение состояния потока обновлений Telegram не завершилось за 5 с"
            );
        }
    }

    private async Task StopSaverAsync()
    {
        try
        {
            await _saver
                .StopAsync(CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(5), _timeProvider, CancellationToken.None);
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("Фоновый цикл сохранения состояния Telegram не остановился за 5 с");
        }
    }

    private async Task FlushPeersOnStopAsync()
    {
        try
        {
            await FlushPeerCollectorAsync(CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(5), _timeProvider, CancellationToken.None);
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("Выгрузка реестра пиров Telegram не завершилась за 5 с");
        }
    }

    public void Dispose()
    {
        _owner.StateChanged -= OnStateChanged;
        _updates.Dispose();
        _saver.Dispose();
    }

    /// <summary>
    /// Фото и документ лежат в <c>media</c> разными подтипами, а обработчику нужны
    /// конкретные объекты: по ним клиент качает файл.
    /// </summary>
    private static (TL.Photo? Photo, TL.Document? Document) Media(TL.Message message)
    {
        (TL.Photo?, TL.Document?) result = (null, null);

        switch (message.media)
        {
            case TL.MessageMediaPhoto { photo: TL.Photo photo }:
                result = (photo, null);
                break;
            case TL.MessageMediaDocument { document: TL.Document document }:
                result = (null, document);
                break;
        }

        return result;
    }

    /// <summary>Токен бота пуст или не задан: повторять вход бессмысленно.</summary>
    private sealed class BotNotConfiguredException(string message) : Exception(message);
}
