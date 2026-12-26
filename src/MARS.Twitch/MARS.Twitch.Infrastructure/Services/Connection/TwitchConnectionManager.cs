using System.Net;
using System.Threading;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Application.Configuration;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TwitchLib.Api.Interfaces;
using TwitchLib.Client;
using TwitchLib.Client.Enums;
using TwitchLib.Client.Interfaces;
using TwitchLib.Client.Models;
using TwitchLib.Communication.Clients;
using TwitchLib.Communication.Enums;
using TwitchLib.Communication.Interfaces;
using TwitchLib.Communication.Models;

namespace MARS.Twitch.Infrastructure.Services.Connection;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class TwitchConnectionManager
    : IHostedService,
        IAsyncDisposable,
        ITwitchConnectionState,
        ITwitchChatRecovery
{
    private static readonly TimeSpan DisconnectTimeout = TimeSpan.FromSeconds(5);

    private readonly ILogger<TwitchConnectionManager> _logger;
    private readonly IOptionsMonitor<TwitchConfiguration> _twitchOptions;
    private readonly ILoggerFactory _loggerFactory;
    private readonly TokenService? _tokenService;
    private readonly ITwitchAPI? _api;
    private readonly ITwitchChatLivenessState? _livenessState;
    private readonly Func<string, IClient> _transportFactory;
    private readonly Func<IClient, string, ITwitchClient> _clientFactory;
    private volatile ITwitchClient _client;
    private IClient _transport;
    private ConnectionCredentials? _credentials;
    private string _currentOAuth;
    private string _initializedWithToken = string.Empty;
    private readonly IDisposable? _changeToken;
    private bool _initialized;

    public bool IsConnected => _client.IsConnected;

    public string BotName { get; private set; }

    public string JoinedChannels =>
        string.Join(", ", _client.JoinedChannels.Select(c => c.Channel));

    public DateTime? LastConnectedAt { get; private set; }

    public DateTime? LastDisconnectedAt { get; private set; }

    public string? LastDisconnectReason { get; private set; }

    public int ReconnectAttempts { get; private set; }

    public bool IsReconnecting { get; private set; }

    public string ActiveChatAccount { get; private set; } = "owner";

    public bool IsChatFallback { get; private set; }

    private TwitchAccountKind _activeChatKind = TwitchAccountKind.Owner;

    private CancellationTokenSource? _reconnectCts;
    private Task? _reconnectTask;
    private volatile bool _manualDisconnect;
    private volatile bool _stopping;
    private readonly SemaphoreSlim _reconnectLock = new(1, 1);
    private readonly SemaphoreSlim _connectLock = new(1, 1);

    private const int MaxReconnectAttempts = 10;
    private const int BaseDelaySeconds = 2;
    private const int MaxDelaySeconds = 300;

    public ITwitchClient Client { get; }

    public TwitchConnectionManager(
        ILogger<TwitchConnectionManager> logger,
        IOptionsMonitor<TwitchConfiguration> twitchOptions,
        ILoggerFactory loggerFactory,
        TokenService? tokenService = null,
        ITwitchAPI? api = null,
        ITwitchChatLivenessState? livenessState = null
    )
        : this(
            logger,
            twitchOptions,
            loggerFactory,
            tokenService,
            api,
            livenessState,
            transportFactory: null,
            clientFactory: null
        ) { }

    internal TwitchConnectionManager(
        ILogger<TwitchConnectionManager> logger,
        IOptionsMonitor<TwitchConfiguration> twitchOptions,
        ILoggerFactory loggerFactory,
        TokenService? tokenService,
        ITwitchAPI? api,
        ITwitchChatLivenessState? livenessState,
        Func<string, IClient>? transportFactory,
        Func<IClient, string, ITwitchClient>? clientFactory
    )
    {
        _logger = logger;
        _twitchOptions = twitchOptions;
        _loggerFactory = loggerFactory;
        _tokenService = tokenService;
        _api = api;
        _livenessState = livenessState;
        _transportFactory = transportFactory ?? CreateTransportClient;
        _clientFactory = clientFactory ?? CreateTwitchClient;

        var config = twitchOptions.CurrentValue;

        Client = TwitchClientProxy.Create();

        _transport = _transportFactory(config.TransportProtocol);
        _client = _clientFactory(_transport, config.TransportProtocol);

        // Токен чата берётся только из БД (TokenService), куда он попадает через
        // OAuth-флоу сервиса. Конфигурационного фолбэка (Twitch__OAuth) больше нет.
        _currentOAuth = string.Empty;
        BotName = string.Empty;

        _changeToken = twitchOptions.OnChange(OnConfigurationChanged);

        TwitchClientProxy.GetProxyInstance(Client).ReplaceClient(_client);

        WireEvents();

        if (_tokenService is not null)
        {
            _tokenService.TokenAvailable += () => _ = TryReconnectAsync();
            _tokenService.BotTokenAvailable += () => _ = TryReconnectAsync();
        }
    }

    private ConnectionCredentials? TryCreateCredentials(string? oauth)
    {
        if (string.IsNullOrWhiteSpace(oauth))
        {
            _logger.LogWarning(
                "Twitch OAuth не задан (Twitch__OAuth). Подключение к чату будет отложено "
                    + "до появления корректного токена; остальная часть сервиса работает."
            );
            return null;
        }

        return new ConnectionCredentials(BotName, oauth);
    }

    private IClient CreateTransportClient(string protocol)
    {
        var options = new ClientOptions(
            reconnectionPolicy: new NoReconnectionPolicy(),
            useSsl: true,
            disconnectWait: 1500,
            clientType: ClientType.Chat
        );

        if (string.Equals(protocol, "Tcp", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation("Using TCP transport for Twitch connection");
            return new TcpClient(options, _loggerFactory.CreateLogger<TcpClient>());
        }

        _logger.LogInformation("Using WebSocket transport for Twitch connection");
        return new WebSocketClient(options, _loggerFactory.CreateLogger<WebSocketClient>());
    }

    private ITwitchClient CreateTwitchClient(IClient transport, string protocol)
    {
        var isTcp = string.Equals(protocol, "Tcp", StringComparison.OrdinalIgnoreCase);

        return new TwitchClient(
            client: transport,
            protocol: isTcp ? ClientProtocol.TCP : ClientProtocol.WebSocket,
            sendOptions: new SendOptions(),
            loggerFactory: _loggerFactory
        );
    }

    private void WireEvents()
    {
        _client.OnConnected += (_, _) =>
        {
            LastConnectedAt = DateTime.Now;
            ReconnectAttempts = 0;
            IsReconnecting = false;
            _logger.LogInformation("Twitch chat connected as {Bot}", BotName);
            return Task.CompletedTask;
        };

        _client.OnDisconnected += (_, _) =>
        {
            LastDisconnectedAt = DateTime.Now;
            _logger.LogWarning("Twitch chat disconnected");

            if (!_manualDisconnect && !IsReconnecting)
            {
                _ = TryReconnectAsync();
            }

            return Task.CompletedTask;
        };

        _client.OnConnectionError += (_, args) =>
        {
            LastDisconnectedAt = DateTime.Now;
            LastDisconnectReason = args.Error?.Message ?? "Unknown";
            _logger.LogError("Twitch connection error: {Message}", args.Error?.Message);

            if (!_manualDisconnect && !IsReconnecting)
            {
                _ = TryReconnectAsync();
            }

            return Task.CompletedTask;
        };

        // Транспорт (WebSocket/TCP) может получить обрыв от удалённой стороны без
        // штатного закрытия: TwitchLib при этом поднимает OnError, а не
        // OnDisconnected/OnFatality. Подписываемся напрямую, чтобы сразу запустить
        // переподключение, а не ждать ближайшей проверки здоровья (до 30 с).
        _transport.OnError += (_, args) =>
        {
            LastDisconnectedAt = DateTime.Now;
            LastDisconnectReason = args.Exception?.Message ?? "Unknown";
            _logger.LogError("Twitch transport error: {Message}", args.Exception?.Message);

            if (!_manualDisconnect && !IsReconnecting)
            {
                _ = TryReconnectAsync();
            }

            return Task.CompletedTask;
        };

        // При невалидном токене Twitch отвечает NOTICE "Login authentication failed"
        // и сразу закрывает соединение без close-фрейма (dev.twitch.tv/docs/chat/irc).
        // Фиксируем понятную причину для /status; ретраи пойдут через transport
        // OnError и health-check, которые каждый раз берут актуальный токен из БД,
        // поэтому после повторной авторизации переподключение произойдёт само.
        _client.OnIncorrectLogin += async (_, _) =>
        {
            try
            {
                LastDisconnectedAt = DateTime.Now;
                LastDisconnectReason = "Login authentication failed";
                _logger.LogError(
                    "Twitch отклонил токен чата (Login authentication failed). "
                        + "Пройдите авторизацию заново (/twitch-auth) — после появления "
                        + "валидного токена в БД подключение восстановится автоматически."
                );

                if (_tokenService is not null)
                {
                    await _tokenService.MarkNeedsReauthAsync(
                        _activeChatKind,
                        "chat login authentication failed"
                    );
                }

                _ = TryReconnectAsync();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Ошибка обработки отказа входа Twitch");
            }
        };
    }

    private void OnConfigurationChanged(TwitchConfiguration config, string? name)
    {
        var currentProtocol = _transport is TcpClient ? "Tcp" : "WebSocket";

        if (
            !string.Equals(
                currentProtocol,
                config.TransportProtocol,
                StringComparison.OrdinalIgnoreCase
            ) && !_manualDisconnect
        )
        {
            _logger.LogWarning(
                "Twitch transport protocol change from {Old} to {New} requires service restart.",
                currentProtocol,
                config.TransportProtocol
            );
        }

        // OAuth-токен чата теперь живёт только в БД (TokenService) и обновляется
        // через OAuth-флоу сервиса; изменения в конфигурации на него не влияют.
    }

    private Timer? _healthCheckTimer;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _stopping = false;
            _reconnectCts = new CancellationTokenSource();
            _manualDisconnect = false;
            await EnsureInitializedAndConnected(cancellationToken);

            // TwitchLib не генерирует OnDisconnected при NormalClosure (чистое
            // закрытие WebSocket), поэтому наша логика переподключения не
            // срабатывает. Периодическая проверка обнаруживает разрыв и
            // запускает переподключение.
            _healthCheckTimer = new Timer(
                _ => _ = HealthCheckAsync(),
                null,
                TimeSpan.FromSeconds(30),
                TimeSpan.FromSeconds(30)
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect Twitch client on startup");
        }
    }

    private async Task HealthCheckAsync()
    {
        if (_stopping || _manualDisconnect)
        {
            return;
        }

        try
        {
            await _reconnectLock.WaitAsync();
            try
            {
                if (_stopping || _manualDisconnect || _client.IsConnected)
                {
                    return;
                }

                _logger.LogWarning(
                    "Twitch chat disconnected (health check), attempting reconnect..."
                );
                await EnsureInitializedAndConnected();
            }
            finally
            {
                _reconnectLock.Release();
            }
        }
        catch (ObjectDisposedException)
        {
            // Service is stopping or already disposed.
        }
        catch (OperationCanceledException)
        {
            // Service is stopping.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Health check reconnect failed");
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        try
        {
            _stopping = true;
            _healthCheckTimer?.Dispose();
            _healthCheckTimer = null;
            _manualDisconnect = true;

            await _reconnectLock.WaitAsync(cancellationToken);
            try
            {
                if (_reconnectCts is not null)
                {
                    await _reconnectCts.CancelAsync();
                }

                if (_reconnectTask != null)
                {
                    try
                    {
                        await _reconnectTask.WaitAsync(cancellationToken);
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Ошибка фонового переподключения Twitch при остановке"
                        );
                    }
                }

                if (_client.IsConnected)
                {
                    await DisconnectClientSafeAsync(cancellationToken);
                }

                _reconnectCts?.Dispose();
                _reconnectCts = null;
            }
            finally
            {
                _reconnectLock.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Остановка Twitch client отменена");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while stopping Twitch client");
        }
    }

    public async ValueTask DisposeAsync()
    {
        _changeToken?.Dispose();

        await StopAsync(CancellationToken.None);

        (_transport as IDisposable)?.Dispose();
        _reconnectLock.Dispose();
        _connectLock.Dispose();
    }

    public string GetStatus()
    {
        var joined = string.Join(", ", _client.JoinedChannels.Select(c => c.Channel));
        var liveness = _livenessState?.Snapshot;
        return $"Connected: {IsConnected}\n"
            + $"JoinedChannels: {(string.IsNullOrWhiteSpace(joined) ? "-" : joined)}\n"
            + $"LastConnectedAt: {LastConnectedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-"}\n"
            + $"LastDisconnectedAt: {LastDisconnectedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-"}\n"
            + $"LastDisconnectReason: {LastDisconnectReason ?? "-"}\n"
            + $"ReconnectAttempts: {ReconnectAttempts}\n"
            + $"IsReconnecting: {IsReconnecting}\n"
            + $"LastProbeAt: {liveness?.LastProbeAtUtc?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-"}\n"
            + $"LastProbeSucceeded: {liveness?.LastProbeSucceeded?.ToString() ?? "-"}\n"
            + $"LastProbeError: {liveness?.LastProbeError ?? "-"}\n"
            + $"LastProbeLatencyMs: {liveness?.LastProbeLatencyMs?.ToString() ?? "-"}\n"
            + $"LastPingAt: {liveness?.LastPingAtUtc?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-"}";
    }

    public async Task<bool> ReconnectAsync()
    {
        _logger.LogInformation("Manual Twitch reconnect requested");
        return await ForceReconnectAsync("manual-reconnect", CancellationToken.None);
    }

    public async Task<bool> ForceReconnectAsync(
        string reason,
        CancellationToken cancellationToken = default
    )
    {
        var normalizedReason = string.IsNullOrWhiteSpace(reason)
            ? "forced-reconnect"
            : reason.Trim();

        try
        {
            await _reconnectLock.WaitAsync(cancellationToken);
            try
            {
                if (_stopping)
                {
                    return false;
                }

                _manualDisconnect = true;
                LastDisconnectReason = normalizedReason;
                _logger.LogWarning(
                    "Принудительное восстановление подключения чата Twitch: {Reason}",
                    normalizedReason
                );

                if (_reconnectCts is not null)
                {
                    try
                    {
                        await _reconnectCts.CancelAsync();
                    }
                    catch (ObjectDisposedException)
                    {
                        // The CTS was already replaced or disposed by stop.
                    }
                }

                var backgroundReconnect = _reconnectTask;
                if (backgroundReconnect is not null)
                {
                    try
                    {
                        await backgroundReconnect.WaitAsync(cancellationToken);
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Ошибка фонового переподключения Twitch перед восстановлением"
                        );
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                ReconnectAttempts = 0;
                IsReconnecting = false;
                _reconnectTask = null;
                _reconnectCts?.Dispose();
                _reconnectCts = new CancellationTokenSource();

                try
                {
                    return await EnsureInitializedAndConnected(
                        cancellationToken,
                        forceRecreate: true
                    );
                }
                catch
                {
                    await ResetForcedConnectionAsync();
                    throw;
                }
            }
            finally
            {
                _manualDisconnect = _stopping;
                _reconnectLock.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Принудительное восстановление подключения Twitch отменено: {Reason}",
                normalizedReason
            );
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reconnect Twitch client");
            return false;
        }
    }

    private async Task TryReconnectAsync()
    {
        await _reconnectLock.WaitAsync();
        try
        {
            if (
                _stopping
                || IsReconnecting
                || _manualDisconnect
                || _client.IsConnected
                || _reconnectCts?.Token.IsCancellationRequested == true
            )
            {
                return;
            }

            IsReconnecting = true;
            _reconnectTask = ReconnectLoopAsync(_reconnectCts!.Token);
        }
        finally
        {
            _reconnectLock.Release();
        }
    }

    private async Task ReconnectLoopAsync(CancellationToken cancellationToken)
    {
        while (
            !cancellationToken.IsCancellationRequested && ReconnectAttempts < MaxReconnectAttempts
        )
        {
            ReconnectAttempts++;

            var delay = CalculateReconnectDelay(ReconnectAttempts);
            _logger.LogInformation(
                "Attempting to reconnect to Twitch (attempt {Attempt}/{Max}) in {Delay} seconds...",
                ReconnectAttempts,
                MaxReconnectAttempts,
                delay.TotalSeconds
            );

            try
            {
                await Task.Delay(delay, cancellationToken);

                if (_client.IsConnected)
                {
                    _logger.LogInformation("Already connected, stopping reconnect attempts");
                    IsReconnecting = false;
                    return;
                }

                var connected = await EnsureInitializedAndConnected(cancellationToken);

                if (connected)
                {
                    _logger.LogInformation("Successfully reconnected to Twitch");
                    IsReconnecting = false;
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Reconnect cancelled");
                IsReconnecting = false;
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reconnect attempt {Attempt} failed", ReconnectAttempts);
            }
        }

        if (ReconnectAttempts >= MaxReconnectAttempts)
        {
            _logger.LogError(
                "Failed to reconnect to Twitch after {MaxAttempts} attempts.",
                MaxReconnectAttempts
            );
        }

        IsReconnecting = false;
    }

    private static TimeSpan CalculateReconnectDelay(int attempt)
    {
        var delaySeconds = Math.Min(BaseDelaySeconds * Math.Pow(2, attempt - 1), MaxDelaySeconds);
        return TimeSpan.FromSeconds(delaySeconds);
    }

    private async Task<bool> EnsureInitializedAndConnected(
        CancellationToken cancellationToken = default,
        bool forceRecreate = false
    )
    {
        // Токен чата берётся только из БД (TokenService), куда он попадает
        // через OAuth-флоу сервиса. Конфигурационного фолбэка больше нет.
        if (_tokenService is null)
        {
            _logger.LogWarning("TokenService недоступен — подключение к чату отложено.");
            if (forceRecreate)
            {
                await ResetForcedConnectionAsync();
            }

            return false;
        }

        TokenInfo? dbToken = null;
        var selectedKind = TwitchAccountKind.Owner;
        string? login = null;

        foreach (var kind in new[] { TwitchAccountKind.Bot, TwitchAccountKind.Owner })
        {
            TokenInfo? candidate;
            try
            {
                candidate = await _tokenService.GetValidTokenAsync(kind, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось получить токен {Kind} из TokenService", kind);
                continue;
            }

            if (candidate is null || string.IsNullOrWhiteSpace(candidate.AccessToken))
            {
                continue;
            }

            var (resolvedLogin, rejected) = await ResolveLoginAsync(candidate.AccessToken);
            if (rejected)
            {
                _logger.LogWarning(
                    "Токен чата Twitch ({Kind}) отклонён Helix; требуется повторная авторизация.",
                    kind
                );
                await _tokenService.MarkNeedsReauthAsync(kind, "helix users rejected token");
                continue;
            }

            if (string.IsNullOrWhiteSpace(resolvedLogin))
            {
                _logger.LogWarning(
                    "Не удалось определить логин владельца токена (GET /users). "
                        + "Подключение к чату отложено."
                );
                if (forceRecreate)
                {
                    await ResetForcedConnectionAsync();
                }

                return false;
            }

            dbToken = candidate;
            selectedKind = kind;
            login = resolvedLogin;
            break;
        }

        if (dbToken is null || string.IsNullOrWhiteSpace(login))
        {
            _logger.LogWarning(
                "Токен Twitch не найден в БД. Пройдите авторизацию (кнопка на /twitch-auth "
                    + "или ссылка из Telegram). Подключение к чату отложено."
            );
            if (forceRecreate)
            {
                await ResetForcedConnectionAsync();
            }

            return false;
        }

        return await ApplyConnectionAsync(
            dbToken.AccessToken,
            login,
            selectedKind,
            forceRecreate,
            cancellationToken
        );
    }

    internal async Task<bool> ApplyConnectionAsync(
        string accessToken,
        string login,
        TwitchAccountKind chatAccountKind,
        bool forceRecreate,
        CancellationToken cancellationToken = default
    )
    {
        _activeChatKind = chatAccountKind;
        ActiveChatAccount = chatAccountKind.ToString().ToLowerInvariant();
        IsChatFallback = chatAccountKind == TwitchAccountKind.Owner;

        if (
            !forceRecreate
            && _initialized
            && string.Equals(_initializedWithToken, accessToken, StringComparison.Ordinal)
            && _client.IsConnected
        )
        {
            return true;
        }

        BotName = login;
        _currentOAuth = accessToken;
        _credentials = TryCreateCredentials(_currentOAuth);

        if (_credentials is null)
        {
            if (forceRecreate)
            {
                await ResetForcedConnectionAsync();
            }

            return false;
        }

        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            // Пока мы получали токен и резолвили логин, другой поток (reconnect-loop
            // или параллельный health-check) мог уже подключиться с тем же токеном.
            // Ранний чек до лока это состояние не видит — не рвём свежее соединение.
            // Принудительное восстановление этот чек обходит: на «зомби» IsConnected
            // остаётся true, хотя трафик уже не идёт.
            if (
                !forceRecreate
                && _initialized
                && string.Equals(_initializedWithToken, accessToken, StringComparison.Ordinal)
                && _client.IsConnected
            )
            {
                return true;
            }

            await ReplaceClientCoreAsync(cancellationToken);

            var channels = ResolveChannels(
                chatAccountKind,
                _twitchOptions.CurrentValue.ChatProbeChannel
            );
            _client.Initialize(_credentials, channels);
            _initialized = true;
            _initializedWithToken = accessToken;

            if (!_client.IsConnected)
            {
                try
                {
                    await _client.ConnectAsync();
                }
                catch (InvalidOperationException ex)
                {
                    _logger.LogError(ex, "Failed to connect to Twitch");
                }
            }

            return _client.IsConnected;
        }
        finally
        {
            _connectLock.Release();
        }
    }

    internal static List<string> ResolveChannels(
        TwitchAccountKind chatAccountKind,
        string? configuredProbeChannel
    )
    {
        var channels = new List<string>
        {
            TwitchChatChannels.Normalize(TwitchConstants.Channel) ?? TwitchConstants.Channel,
        };
        if (chatAccountKind != TwitchAccountKind.Bot)
        {
            return channels;
        }

        var botChannel = TwitchChatChannels.ResolveProbeChannel(configuredProbeChannel);
        if (!channels.Contains(botChannel, StringComparer.OrdinalIgnoreCase))
        {
            channels.Add(botChannel);
        }

        return channels;
    }

    private async Task ReplaceClientCoreAsync(CancellationToken cancellationToken)
    {
        await DisconnectClientSafeAsync(cancellationToken);

        // Старый транспорт больше не используется — освобождаем его сокет и
        // внутренние буферы, иначе они утекают при каждом переподключении.
        (_transport as IDisposable)?.Dispose();

        var config = _twitchOptions.CurrentValue;
        _transport = _transportFactory(config.TransportProtocol);
        _client = _clientFactory(_transport, config.TransportProtocol);
        _initialized = false;
        _initializedWithToken = string.Empty;
        WireEvents();
        TwitchClientProxy.GetProxyInstance(Client).ReplaceClient(_client);
    }

    private async Task ResetForcedConnectionAsync()
    {
        await _connectLock.WaitAsync();
        try
        {
            await ReplaceClientCoreAsync(CancellationToken.None);
        }
        finally
        {
            _connectLock.Release();
        }
    }

    private async Task DisconnectClientSafeAsync(CancellationToken cancellationToken)
    {
        if (!_client.IsConnected)
        {
            return;
        }

        try
        {
            await _client.DisconnectAsync().WaitAsync(DisconnectTimeout, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось отключить старый клиент Twitch");
        }
    }

    private async Task<(string? Login, bool IsRejected)> ResolveLoginAsync(string accessToken)
    {
        if (_api is null)
        {
            return (null, false);
        }

        try
        {
            var response = await _api.Helix.Users.GetUsersAsync(accessToken: accessToken);
            return (response.Users.FirstOrDefault()?.Login, false);
        }
        catch (Exception ex) when (IsExplicitTokenRejection(ex))
        {
            _logger.LogWarning(ex, "Helix отклонил токен чата Twitch");
            return (null, true);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось получить логин владельца токена из Helix");
            return (null, false);
        }
    }

    private static bool IsExplicitTokenRejection(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (
                current is HttpRequestException
                {
                    StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest
                }
            )
            {
                return true;
            }

            if (
                current.Message.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase)
                || current.Message.Contains(
                    "invalid refresh token",
                    StringComparison.OrdinalIgnoreCase
                )
                || current.Message.Contains(
                    "invalid oauth token",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return true;
            }
        }

        return false;
    }
}
