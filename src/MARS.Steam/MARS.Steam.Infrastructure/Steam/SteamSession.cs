using System.Collections.Concurrent;
using System.Globalization;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using Microsoft.Extensions.Logging;
using SteamKit2;
using SteamKit2.Internal;

namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Соединение со Steam: вход по refresh token, presence и данные лобби.
/// </summary>
/// <remarks>
/// <para>
/// Presence запрашивается с флагом <see cref="EClientPersonaStateFlag.RichPresence"/>
/// и обновляется колбэками: Steam присылает <c>ClientPersonaState</c> сам,
/// когда игра или лобби меняются.
/// </para>
/// <para>
/// Данные лобби сервис только спрашивает: <c>CMsgClientMMSGetLobbyData</c> не
/// вступает в лобби и не меняет его состояние. Молчание в ответ — норма, а не
/// ошибка: сообщение уходит с пустыми полями.
/// </para>
/// </remarks>
public sealed class SteamSession
    : ISteamSession,
        ISteamLobbyDetailsProvider,
        ISteamAuthTicketProvider
{
    private static readonly TimeSpan LogonTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan LobbyTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan TicketTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan FriendInviteTimeout = TimeSpan.FromSeconds(10);
    private readonly SemaphoreSlim _ticketGate = new(1, 1);

    // Протоколы не ограничиваем: SteamDirectory больше не выдаёт TCP-серверы,
    // и выбор только Tcp оставляет пустой список кандидатов.
    private readonly SteamConfiguration _configuration = SteamConfiguration.Create(configurator =>
        configurator.WithConnectionTimeout(LogonTimeout)
    );

    private readonly ConcurrentDictionary<ulong, SteamPresence> _presence = new();
    private readonly ConcurrentDictionary<ulong, SteamPresenceSnapshot> _snapshots = new();
    private readonly ConcurrentQueue<SteamIncomingInvite> _pendingInvites = new();
    private readonly ILogger<SteamSession> _logger;

    /// <summary>Ожидающие ответа на запрос данных лобби: ключ — lobby_id.</summary>
    internal readonly ConcurrentDictionary<
        ulong,
        TaskCompletionSource<CMsgClientMMSLobbyData>
    > LobbyWaiters = new();

    /// <summary>Ожидающие FriendAddedCallback: ключ — SteamID64 цели.</summary>
    internal readonly ConcurrentDictionary<
        ulong,
        TaskCompletionSource<SteamFriendInviteResult>
    > FriendInviteWaiters = new();

    /// <summary>Текущее соединение; внутреннее — чтобы тесты подставляли клиент без сети.</summary>
    internal SteamClient? Client;

    private CancellationTokenSource? _pumpCancellation;
    private Task? _pump;
    private IDisposable? _friendsListSubscription;
    private IDisposable? _friendAddedSubscription;
    private IDisposable? _loggedOffSubscription;
    private IDisposable? _friendMsgSubscription;
    private IDisposable? _chatInviteSubscription;

    // Steam выбивает сессию при входе с тем же аккаунтом в другом месте.
    // Причина приходит в LoggedOffCallback, а DisconnectedCallback её не несёт.
    private volatile bool _sessionReplaced;

    public SteamSession(ILogger<SteamSession> logger)
    {
        _logger = logger;
    }

    public bool IsConnected => Client?.IsConnected == true;

    public string? SteamId64 { get; private set; }

    public string? AccountName { get; private set; }

    public bool IsSessionReplaced => _sessionReplaced;

    /// <summary>Список друзей, наполняемый по событиям SteamKit2.</summary>
    public SteamFriendRegistry Friends { get; } = new();

    public bool IsFriend(string steamId64) =>
        ulong.TryParse(steamId64, out var steamId) && Friends.IsFriend(steamId);

    public SteamPresenceSnapshot GetPresenceSnapshot(string steamId64) =>
        ulong.TryParse(steamId64, out var raw) && _snapshots.TryGetValue(raw, out var snapshot)
            ? snapshot
            : new SteamPresenceSnapshot(false, false, 0);

    Task<SteamLobbyDetails?> ISteamLobbyDetailsProvider.GetAsync(
        int appId,
        string lobbyId,
        CancellationToken cancellationToken
    ) => GetLobbyDetailsAsync(appId, lobbyId, cancellationToken);

    public IReadOnlyList<SteamIncomingInvite> TakePendingInvites()
    {
        var invites = new List<SteamIncomingInvite>();

        while (_pendingInvites.TryDequeue(out var invite))
        {
            invites.Add(invite);
        }

        return invites;
    }

    internal void OnFriendMessage(EChatEntryType entryType, ulong senderSteamId, string? message)
    {
        var sender = senderSteamId.ToString(CultureInfo.InvariantCulture);
        var length = message?.Length ?? 0;

        try
        {
            switch (entryType)
            {
                case EChatEntryType.InviteGame:
                    _logger.LogInformation(
                        "Получено приглашение InviteGame в ЛС Steam от {Sender}: длина {Length}",
                        sender,
                        length
                    );

                    if (
                        SteamLobbyInviteParser.TryParseInviteGame(
                            message,
                            out var appId,
                            out var lobbyId,
                            out var ownerSteamId64
                        )
                    )
                    {
                        _pendingInvites.Enqueue(
                            new SteamIncomingInvite(sender, appId, lobbyId, ownerSteamId64)
                        );
                    }
                    else
                    {
                        // Сырой текст ЛС — приватный контент и бывает большим:
                        // в журнал только метаданные сообщения.
                        LogUnrecognizedMessage(sender, entryType, length);
                    }

                    break;

                case EChatEntryType.ChatMsg:
                    if (
                        SteamLobbyInviteParser.TryParseChatMessage(
                            message,
                            out var chatAppId,
                            out var chatLobbyId,
                            out var chatOwnerSteamId64
                        )
                    )
                    {
                        _pendingInvites.Enqueue(
                            new SteamIncomingInvite(
                                sender,
                                chatAppId,
                                chatLobbyId,
                                chatOwnerSteamId64
                            )
                        );
                    }

                    break;
            }
        }
        catch (Exception ex)
        {
            // Ошибка разбора одного сообщения не должна ронять поток колбэков Steam.
            _logger.LogDebug(
                ex,
                "Ошибка обработки сообщения Steam от {Sender}: тип {EntryType}, длина {Length}",
                sender,
                entryType,
                length
            );
        }
    }

    internal void OnChatInvite(SteamFriends.ChatInviteCallback callback) =>
        OnChatInvite(
            callback.ChatRoomType,
            callback.ChatRoomID.ConvertToUInt64(),
            callback.PatronID.ConvertToUInt64()
        );

    internal void OnChatInvite(EChatRoomType chatRoomType, ulong chatRoomId, ulong patronId)
    {
        var sender = patronId.ToString(CultureInfo.InvariantCulture);
        var lobbyId = chatRoomId.ToString(CultureInfo.InvariantCulture);

        try
        {
            if (chatRoomType != EChatRoomType.Lobby)
            {
                _logger.LogDebug(
                    "Приглашение в чат Steam от {Sender} пропущено: тип {ChatRoomType}",
                    sender,
                    chatRoomType
                );

                return;
            }

            if (chatRoomId == 0)
            {
                _logger.LogDebug(
                    "Приглашение в лобби Steam от {Sender} пропущено: нулевой ChatRoomID",
                    sender
                );

                return;
            }

            var snapshot = GetPresenceSnapshot(sender);

            _logger.LogInformation(
                "Получено приглашение ChatInviteCallback в лобби от {Sender}: lobbyId {LobbyId}, appId {AppId}",
                sender,
                lobbyId,
                snapshot.AppId
            );

            if (snapshot.AppId == 0)
            {
                _logger.LogDebug(
                    "Приглашение в лобби Steam от {Sender} ({LobbyId}) пропущено: appId неизвестен",
                    sender,
                    lobbyId
                );

                return;
            }

            _pendingInvites.Enqueue(
                new SteamIncomingInvite(sender, snapshot.AppId, lobbyId, OwnerSteamId64: null)
            );
        }
        catch (Exception ex)
        {
            // Ошибка разбора одного сообщения не должна ронять поток колбэков Steam.
            _logger.LogDebug(ex, "Ошибка обработки ChatInviteCallback от {Sender}", sender);
        }
    }

    internal void OnInviteToGame(CMsgClientInviteToGame body)
    {
        var sender = body.steam_id_src.ToString(CultureInfo.InvariantCulture);

        try
        {
            var hasLobby = SteamLobbyInviteParser.TryParseConnectString(
                body.connect_string,
                out var lobbyId
            );
            var snapshot = GetPresenceSnapshot(sender);

            _logger.LogInformation(
                "Получено приглашение ClientInviteToGame от {Sender}: lobbyId {LobbyId}, appId {AppId}",
                sender,
                hasLobby ? lobbyId : string.Empty,
                snapshot.AppId
            );

            if (!hasLobby || snapshot.AppId == 0)
            {
                _logger.LogDebug(
                    "Приглашение ClientInviteToGame от {Sender} пропущено: lobbyId разобран {HasLobby}, appId {AppId}",
                    sender,
                    hasLobby,
                    snapshot.AppId
                );

                return;
            }

            _pendingInvites.Enqueue(
                new SteamIncomingInvite(sender, snapshot.AppId, lobbyId, OwnerSteamId64: null)
            );
        }
        catch (Exception ex)
        {
            // Ошибка разбора одного сообщения не должна ронять поток колбэков Steam.
            _logger.LogDebug(ex, "Ошибка обработки ClientInviteToGame от {Sender}", sender);
        }
    }

    private void LogUnrecognizedMessage(string sender, EChatEntryType entryType, int length) =>
        _logger.LogDebug(
            "Нераспознанное сообщение Steam от {Sender}: тип {EntryType}, длина {Length}",
            sender,
            entryType,
            length
        );

    public async Task<SteamLogonResult> LogOnAsync(
        string? accountName,
        string refreshToken,
        CancellationToken cancellationToken = default
    )
    {
        // SteamKit2 требует имя и токен вместе: без имени LogOn бросает
        // ArgumentException, и цикл ретраев не закончится никогда.
        var details = SteamLogOnDetailsFactory.Create(accountName, refreshToken);

        if (details is null)
        {
            return SteamLogonResult.ReLoginRequired(
                "Войдите в Steam заново в панели: в сохранённой записи нет имени аккаунта."
            );
        }

        // Новая попытка входа: пометка конфликта относится к прошлой сессии.
        _sessionReplaced = false;

        await DisconnectAsync();

        var client = new SteamClient(_configuration);
        var callbacks = new CallbackManager(client);
        AttachHandlers(client);

        var loggedOn = new TaskCompletionSource<SteamUser.LoggedOnCallback>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var connected = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        using var connectedSubscription = callbacks.Subscribe<SteamClient.ConnectedCallback>(_ =>
            connected.TrySetResult()
        );
        using var logonSubscription = callbacks.Subscribe<SteamUser.LoggedOnCallback>(callback =>
            loggedOn.TrySetResult(callback)
        );
        using var disconnectSubscription = callbacks.Subscribe<SteamClient.DisconnectedCallback>(
            _ =>
            {
                var error = new InvalidOperationException("Steam закрыл соединение.");

                connected.TrySetException(error);
                loggedOn.TrySetException(error);
            }
        );

        Client = client;
        _pumpCancellation = new CancellationTokenSource();
        _pump = Task.Run(
            () => PumpAsync(callbacks, _pumpCancellation.Token),
            CancellationToken.None
        );

        // Список друзей — не снимок на момент входа: Steam присылает полный
        // список при изменении и отдельное событие на добавление друга.
        // Подписки живут дольше LogOnAsync, поэтому хранятся в полях.
        _friendsListSubscription = callbacks.Subscribe<SteamFriends.FriendsListCallback>(_ =>
            RefreshFriends()
        );
        _friendAddedSubscription = callbacks.Subscribe<SteamFriends.FriendAddedCallback>(callback =>
            OnFriendAdded(callback.Result, callback.SteamID.ConvertToUInt64())
        );
        _loggedOffSubscription = callbacks.Subscribe<SteamUser.LoggedOffCallback>(callback =>
            OnLoggedOff(callback.Result)
        );
        _friendMsgSubscription = callbacks.Subscribe<SteamFriends.FriendMsgCallback>(callback =>
            OnFriendMessage(callback.EntryType, callback.Sender.ConvertToUInt64(), callback.Message)
        );
        _chatInviteSubscription = callbacks.Subscribe<SteamFriends.ChatInviteCallback>(
            OnChatInvite
        );

        try
        {
            var server = await _configuration.ServerList.GetNextServerCandidateAsync(
                _configuration.ProtocolTypes
            );
            client.Connect(server);

            // WebSocket поднимается асинхронно: LogOn до ConnectedCallback сразу
            // отдаёт NoConnection, так и не дойдя до Steam.
            await connected.Task.WaitAsync(LogonTimeout, cancellationToken);

            var user = client.GetHandler<SteamUser>();
            user?.LogOn(details);

            var callback = await loggedOn.Task.WaitAsync(LogonTimeout, cancellationToken);
            var result = MapLogonResult(callback.Result, callback.ExtendedResult);

            if (!result.Success)
            {
                await DisconnectAsync();
            }
            else
            {
                SteamId64 = callback
                    .ClientSteamID?.ConvertToUInt64()
                    .ToString(CultureInfo.InvariantCulture);
                AccountName = details.Username;

                // Без явного Online Steam считает сессию офлайн и не присылает
                // presence друзей: игру и game_lobby_id.
                client.GetHandler<SteamFriends>()?.SetPersonaState(EPersonaState.Online);

                // Список друзей уже мог прийти событием, но полагаться на
                // порядок колбэков при входе нельзя.
                RefreshFriends();
            }

            return result;
        }
        catch (TimeoutException)
        {
            await DisconnectAsync();

            return SteamLogonResult.Failed("Steam не ответил на вход за 20 секунд.");
        }
        catch (OperationCanceledException)
        {
            await DisconnectAsync();

            throw;
        }
        catch (Exception ex)
        {
            // Сеть до Steam, вход и разбор ответа — всё это отказ входа,
            // а не падение процесса: фоновый цикл решает, что делать дальше.
            await DisconnectAsync();

            return SteamLogonResult.Failed(ex.Message);
        }
    }

    public async Task<IReadOnlyList<SteamPresence>> RequestPresenceAsync(
        IReadOnlyCollection<string> steamIds,
        CancellationToken cancellationToken = default
    )
    {
        var friends = Client?.GetHandler<SteamFriends>();

        if (friends is not null)
        {
            foreach (var steamId in steamIds)
            {
                if (ulong.TryParse(steamId, out var raw))
                {
                    friends.RequestFriendInfo(
                        new SteamID(raw),
                        EClientPersonaStateFlag.Presence
                            | EClientPersonaStateFlag.PlayerName
                            | EClientPersonaStateFlag.GameExtraInfo
                            | EClientPersonaStateFlag.RichPresence
                    );
                }
            }
        }

        // Небольшая пауза: ответ Steam на запрос приходит тем же потоком
        // колбэков, и без неё снимок всегда был бы на один тик позади.
        await Task.Delay(TimeSpan.FromMilliseconds(300), cancellationToken);

        var result = new List<SteamPresence>();

        foreach (var steamId in steamIds)
        {
            if (
                ulong.TryParse(steamId, out var raw) && _presence.TryGetValue(raw, out var presence)
            )
            {
                result.Add(presence);
            }
        }

        return result;
    }

    public async Task<SteamLobbyDetails?> GetLobbyDetailsAsync(
        int appId,
        string lobbyId,
        CancellationToken cancellationToken = default
    )
    {
        var client = Client;

        if (client is null || !ulong.TryParse(lobbyId, out var lobby))
        {
            return null;
        }

        var waiter = new TaskCompletionSource<CMsgClientMMSLobbyData>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        LobbyWaiters[lobby] = waiter;

        try
        {
            client.Send(
                new ClientMsgProtobuf<CMsgClientMMSGetLobbyData>(EMsg.ClientMMSGetLobbyData)
                {
                    Body = new CMsgClientMMSGetLobbyData
                    {
                        app_id = (uint)appId,
                        steam_id_lobby = lobby,
                    },
                }
            );

            var message = await waiter.Task.WaitAsync(LobbyTimeout, cancellationToken);

            return new SteamLobbyDetails(
                message.num_members > 0 ? message.num_members : message.members.Count,
                message.max_members,
                message.steam_id_owner == 0
                    ? null
                    : message.steam_id_owner.ToString(CultureInfo.InvariantCulture),
                // lobby_type 0 — публичное лобби. Остальные типы предполагают
                // приглашение, и «незаходимо» здесь значит именно это.
                message.lobby_type == 0
            );
        }
        catch (TimeoutException)
        {
            _logger.LogDebug(
                "Steam не ответил с данными лобби {LobbyId} за {Seconds} с",
                lobbyId,
                LobbyTimeout.TotalSeconds
            );

            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        finally
        {
            LobbyWaiters.TryRemove(lobby, out _);
        }
    }

    public async Task<SteamAuthTicketResult> GetAuthSessionTicketAsync(
        uint appId,
        CancellationToken cancellationToken = default
    )
    {
        var client = Client;

        if (client is null || !IsConnected)
        {
            return new SteamAuthTicketResult(
                SteamAuthTicketStatus.NotConnected,
                Error: "MARS.Steam не подключён к Steam."
            );
        }

        await _ticketGate.WaitAsync(cancellationToken);
        try
        {
            var handler = client.GetHandler<SteamAuthTicket>();

            if (handler is null)
            {
                return new SteamAuthTicketResult(
                    SteamAuthTicketStatus.Failed,
                    Error: "Обработчик Steam-тикетов не инициализирован."
                );
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TicketTimeout);

            try
            {
                using var info = await handler.GetAuthSessionTicket(appId).WaitAsync(timeout.Token);

                if (info.Ticket is null || info.Ticket.Length == 0)
                {
                    return new SteamAuthTicketResult(
                        SteamAuthTicketStatus.NoAccess,
                        Error: "Steam не выдал тикет для указанной игры."
                    );
                }

                return new SteamAuthTicketResult(
                    SteamAuthTicketStatus.Ok,
                    SteamId64,
                    Convert.ToHexString(info.Ticket)
                );
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
            {
                return new SteamAuthTicketResult(
                    SteamAuthTicketStatus.Failed,
                    Error: "Steam не выдал тикет за 10 секунд."
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось получить Steam-тикет для AppID {AppId}", appId);
                return new SteamAuthTicketResult(
                    SteamAuthTicketStatus.NoAccess,
                    Error: "Steam отклонил выдачу тикета: проверьте доступ к игре."
                );
            }
        }
        finally
        {
            _ticketGate.Release();
        }
    }

    public async Task<SteamFriendInviteResult> InviteFriendAsync(
        string steamId64,
        CancellationToken cancellationToken = default
    )
    {
        var client = Client;
        var friends = client?.GetHandler<SteamFriends>();

        if (client is null || !IsConnected || friends is null)
        {
            return SteamFriendInviteResult.Failed(
                "MARS.Steam не подключён к Steam, запрос в друзья не отправлен."
            );
        }

        return await InviteFriendCoreAsync(friends, steamId64, cancellationToken);
    }

    internal async Task<SteamFriendInviteResult> InviteFriendCoreAsync(
        SteamFriends friends,
        string steamId64,
        CancellationToken cancellationToken = default,
        TimeSpan? timeout = null
    )
    {
        if (!ulong.TryParse(steamId64, out var raw) || !IsSteamId64(steamId64))
        {
            return SteamFriendInviteResult.Failed("Некорректный SteamID64 цели.");
        }

        if (Friends.IsFriend(raw))
        {
            return SteamFriendInviteResult.Ok("Цель уже в друзьях.");
        }

        var waiter = new TaskCompletionSource<SteamFriendInviteResult>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var existing = FriendInviteWaiters.GetOrAdd(raw, waiter);

        if (!ReferenceEquals(existing, waiter))
        {
            return await WaitForFriendInviteAsync(
                raw,
                existing,
                timeout ?? FriendInviteTimeout,
                cancellationToken
            );
        }

        try
        {
            friends.AddFriend(new SteamID(raw));

            return await WaitForFriendInviteAsync(
                raw,
                waiter,
                timeout ?? FriendInviteTimeout,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Не удалось отправить запрос в друзья Steam {SteamId64}",
                steamId64
            );

            return SteamFriendInviteResult.Failed(
                "Не удалось отправить запрос в друзья: Steam недоступен."
            );
        }
        finally
        {
            if (
                FriendInviteWaiters.TryRemove(
                    new KeyValuePair<ulong, TaskCompletionSource<SteamFriendInviteResult>>(
                        raw,
                        waiter
                    )
                )
            )
            {
                waiter.TrySetResult(
                    SteamFriendInviteResult.Failed(
                        "Steam не подтвердил запрос в друзья за 10 секунд (таймаут)."
                    )
                );
            }
        }
    }

    internal async Task<SteamFriendInviteResult> WaitForFriendInviteAsync(
        ulong steamId,
        TaskCompletionSource<SteamFriendInviteResult> waiter,
        TimeSpan timeout,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await waiter.Task.WaitAsync(timeout, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TimeoutException)
        {
            _logger.LogDebug(
                "Steam не ответил на запрос в друзья {SteamId} за {Seconds} с",
                steamId,
                timeout.TotalSeconds
            );

            return SteamFriendInviteResult.Failed(
                "Steam не подтвердил запрос в друзья за 10 секунд (таймаут)."
            );
        }
        catch (OperationCanceledException)
        {
            return SteamFriendInviteResult.Failed(
                "MARS.Steam не подключён к Steam, запрос в друзья не отправлен."
            );
        }
    }

    public async Task DisconnectAsync()
    {
        _pumpCancellation?.Cancel();
        _pumpCancellation?.Dispose();
        _pumpCancellation = null;

        try
        {
            Client?.Disconnect();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Ошибка при отключении от Steam");
        }

        if (_pump is not null)
        {
            try
            {
                await _pump.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
            {
                _logger.LogDebug("Поток колбэков Steam не завершился за 5 секунд");
            }
        }

        _pump = null;
        Client = null;
        _presence.Clear();
        _snapshots.Clear();
        Friends.Clear();

        _friendsListSubscription?.Dispose();
        _friendsListSubscription = null;
        _friendAddedSubscription?.Dispose();
        _friendAddedSubscription = null;
        _loggedOffSubscription?.Dispose();
        _loggedOffSubscription = null;
        _friendMsgSubscription?.Dispose();
        _friendMsgSubscription = null;
        _chatInviteSubscription?.Dispose();
        _chatInviteSubscription = null;
        _pendingInvites.Clear();

        foreach (var waiter in LobbyWaiters.Values)
        {
            waiter.TrySetCanceled();
        }

        LobbyWaiters.Clear();

        foreach (var waiter in FriendInviteWaiters.Values)
        {
            waiter.TrySetCanceled();
        }

        FriendInviteWaiters.Clear();
    }

    /// <summary>
    /// Добавляет обработчики сессии к клиенту SteamKit2.
    /// </summary>
    /// <remarks>
    /// <see cref="SteamAuthTicket"/> и <see cref="SteamFriends"/> SteamKit2
    /// регистрирует сам в конструкторе <see cref="SteamClient"/>: повторный
    /// <see cref="SteamClient.AddHandler"/> того же типа бросает
    /// <see cref="InvalidOperationException"/>.
    /// </remarks>
    internal SteamCallbackProbe AttachHandlers(SteamClient client)
    {
        // temporary diagnostic: снять после выяснения формата приглашения
        var probe = new SteamCallbackProbe(_logger);
        probe.PersonaStateReceived += OnPersonaState;
        probe.LobbyDataReceived += OnLobbyData;
        probe.InviteToGameReceived += OnInviteToGame;
        client.AddHandler(probe);

        return probe;
    }

    /// <summary>
    /// Перечитывает список друзей из SteamKit2.
    /// </summary>
    /// <remarks>
    /// Вызывается по событиям <c>FriendsList</c> и <c>FriendAdded</c>, а не
    /// только при входе: дружба меняется на лету, и закешированный список
    /// оставил бы цель навсегда «не в друзьях» (или наоборот).
    /// </remarks>
    internal void RefreshFriends()
    {
        var friends = Client?.GetHandler<SteamFriends>();

        if (friends is null)
        {
            return;
        }

        var friendIds = new List<ulong>();

        for (var index = 0; index < friends.GetFriendCount(); index++)
        {
            var friendId = friends.GetFriendByIndex(index);

            if (friends.GetFriendRelationship(friendId) == EFriendRelationship.Friend)
            {
                friendIds.Add(friendId.ConvertToUInt64());
            }
        }

        Friends.Replace(friendIds);
    }

    internal static SteamLogonResult MapLogonResult(EResult result, EResult extendedResult)
    {
        if (result == EResult.OK)
        {
            return SteamLogonResult.Ok();
        }

        var message = $"{result} ({extendedResult})";

        // Отказ именно в токене: повторять вход бессмысленно до новой выдачи
        // токена, иначе сервис крутит логин в цикле и ловит ограничение Steam.
        var revoked =
            result
            is EResult.InvalidPassword
                or EResult.Revoked
                or EResult.Expired
                or EResult.LoggedInElsewhere
                or EResult.LogonSessionReplaced
                or EResult.AccountDisabled
                or EResult.AccountNotFound;

        return revoked
            ? SteamLogonResult.ReLoginRequired(message)
            : SteamLogonResult.Failed(message);
    }

    internal static SteamFriendInviteResult MapFriendInviteResult(EResult result) =>
        result switch
        {
            EResult.OK => SteamFriendInviteResult.Ok("Запрос в друзья отправлен."),
            EResult.DuplicateRequest => SteamFriendInviteResult.Ok(
                "Запрос в друзья уже отправлен."
            ),
            EResult.LimitedUserAccount => SteamFriendInviteResult.Failed(
                "Не удалось отправить запрос в друзья: аккаунт Steam ограничен."
            ),
            EResult.AccountLimitExceeded => SteamFriendInviteResult.Failed(
                "Не удалось отправить запрос в друзья: исчерпан лимит аккаунта Steam на друзей и запросы."
            ),
            EResult.RateLimitExceeded => SteamFriendInviteResult.Failed(
                "Steam ограничил частоту запросов в друзья, попробуйте позже."
            ),
            EResult.Blocked or EResult.Ignored => SteamFriendInviteResult.Failed(
                "Пользователь заблокировал или игнорирует запросы в друзья."
            ),
            EResult.Timeout => SteamFriendInviteResult.Failed(
                "Steam не ответил на запрос в друзья (таймаут)."
            ),
            _ => SteamFriendInviteResult.Failed($"Steam отклонил запрос в друзья: {result}."),
        };

    internal async Task PumpAsync(CallbackManager callbacks, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await callbacks.RunWaitCallbackAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Штатная остановка.
        }
        catch (Exception ex)
        {
            // Без потока колбэков presence замирает: следующий тик цикла
            // увидит IsConnected == false и переподключится с backoff.
            _logger.LogWarning(ex, "Поток колбэков Steam остановился");
        }
    }

    internal void OnPersonaState(CMsgClientPersonaState state)
    {
        var flags = (EClientPersonaStateFlag)state.status_flags;
        var hasGameData = (flags & EClientPersonaStateFlag.GameDataBlob) != 0;
        var hasStatus = (flags & EClientPersonaStateFlag.Status) != 0;

        foreach (var friend in state.friends)
        {
            _presence.TryGetValue(friend.friendid, out var current);
            _snapshots.TryGetValue(friend.friendid, out var snapshot);

            var appId = current?.AppId ?? 0;
            var lobby = current?.LobbyId;

            // Steam отвечает на RequestFriendData урезанным набором флагов
            // (без GameDataBlob и Status) и пустыми полями игры. Такое
            // сообщение не должно затирать снимок, полученный push-обновлением.
            if (hasGameData)
            {
                appId = (int)friend.game_played_app_id;
                lobby =
                    friend.game_lobby_id == 0
                        ? null
                        : friend.game_lobby_id.ToString(CultureInfo.InvariantCulture);
            }

            var isOnline = hasStatus ? friend.persona_state != 0 : snapshot?.IsOnline ?? false;
            var hasFullState = (snapshot?.HasFullState ?? false) || hasGameData || hasStatus;

            _presence[friend.friendid] = new SteamPresence(
                friend.friendid.ToString(CultureInfo.InvariantCulture),
                appId,
                lobby
            );
            _snapshots[friend.friendid] = new SteamPresenceSnapshot(hasFullState, isOnline, appId);
        }
    }

    internal void OnLobbyData(CMsgClientMMSLobbyData message)
    {
        if (LobbyWaiters.TryGetValue(message.steam_id_lobby, out var waiter))
        {
            waiter.TrySetResult(message);
        }
    }

    internal void OnFriendAdded(EResult result, ulong steamId)
    {
        if (FriendInviteWaiters.TryRemove(steamId, out var waiter))
        {
            waiter.TrySetResult(MapFriendInviteResult(result));
        }

        RefreshFriends();
    }

    /// <summary>
    /// Запоминает причину выхода из Steam: конфликт сессий означает, что
    /// переподключаться нельзя до нового входа.
    /// </summary>
    internal void OnLoggedOff(EResult result)
    {
        _sessionReplaced = result is EResult.LoggedInElsewhere or EResult.LogonSessionReplaced;
    }

    private static bool IsSteamId64(string? value) =>
        value is { Length: 17 } && value.All(char.IsAsciiDigit);
}
