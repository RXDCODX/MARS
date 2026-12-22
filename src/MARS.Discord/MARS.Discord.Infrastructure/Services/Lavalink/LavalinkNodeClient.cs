using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.Options;

namespace MARS.Discord.Infrastructure.Services.Lavalink;

/// <summary>
/// Клиент узла Lavalink v4: WebSocket только для событий, управление плеером
/// по REST API узла.
/// </summary>
/// <remarks>
/// <para>
/// Lavalink v4 не принимает команды в WebSocket: сервер отвечает на текстовые
/// сообщения предупреждением «please use the REST api» (см.
/// <c>SocketServer.handleTextMessage</c> в исходниках 4.x). Поэтому voiceUpdate,
/// play, stop и destroy уходят в
/// <c>/v4/sessions/{sessionId}/players/{guildId}</c>.
/// </para>
/// <para>
/// Ошибки сети не пробрасываются наружу: вызовы возвращают <c>false</c>/<c>null</c>
/// и пишут предупреждение. Фоновый цикл переподключается с задержкой не меньше
/// двух секунд.
/// </para>
/// </remarks>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class LavalinkNodeClient : ILavalinkNodeClient, IAsyncDisposable
{
    private const int ReceiveBufferSize = 8192;
    private const int HttpResponseTimeoutSeconds = 15;

    /// <summary>Сколько символов тела ответа узла попадает в лог.</summary>
    private const int MaxResponseBodyLogLength = 512;

    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MinReconnectDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan MaxReconnectDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DisposeTimeout = TimeSpan.FromSeconds(5);

    private readonly LavalinkOptions _options;
    private readonly ILogger<LavalinkNodeClient> _logger;
    private readonly HttpClient _http;
    private readonly Uri _websocketUri;
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly SemaphoreSlim _playerGate = new(1, 1);
    private readonly CancellationTokenSource _disposeCts = new();

    private Task? _connectionLoop;
    private TaskCompletionSource<bool>? _readySignal;
    private volatile ClientWebSocket? _socket;
    private volatile string? _nodeSessionId;
    private int _disposed;

    public LavalinkNodeClient(IOptions<LavalinkOptions> options, ILogger<LavalinkNodeClient> logger)
    {
        _options = options.Value;
        _logger = logger;

        var host = NormalizeHost(_options.Host);
        var secure = IsSecureHost(_options.Host);
        var httpScheme = secure ? "https" : "http";
        var websocketScheme = secure ? "wss" : "ws";

        _http = new HttpClient
        {
            BaseAddress = new Uri(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{httpScheme}://{host}:{_options.Port}/"
                )
            ),
            Timeout = TimeSpan.FromSeconds(HttpResponseTimeoutSeconds),
        };

        if (!string.IsNullOrWhiteSpace(_options.Password))
        {
            _http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", _options.Password);
        }
        else
        {
            _logger.LogWarning("Lavalink: пароль узла не задан, REST-запросы будут отклонены");
        }

        _websocketUri = new Uri(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{websocketScheme}://{host}:{_options.Port}/v4/websocket"
            )
        );
    }

    public bool IsConnected =>
        _socket?.State == WebSocketState.Open && !string.IsNullOrWhiteSpace(_nodeSessionId);

    public string? SessionId => _nodeSessionId;

    public event Action<string>? NodeReady;

    public event Action<LavalinkTrackEndEvent>? TrackEnded;

    public async Task<bool> ConnectAsync(
        string botUserId,
        CancellationToken cancellationToken = default
    )
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return false;
        }

        var userId = string.IsNullOrWhiteSpace(botUserId) ? _options.UserId : botUserId.Trim();
        if (string.IsNullOrWhiteSpace(userId))
        {
            _logger.LogWarning("Lavalink: не задан User-Id бота, подключение невозможно");
            return false;
        }

        await _connectGate.WaitAsync(cancellationToken);
        try
        {
            if (IsConnected)
            {
                return true;
            }

            if (_connectionLoop is null || _connectionLoop.IsCompleted)
            {
                var ready = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously
                );
                _readySignal = ready;
                _connectionLoop = Task.Run(
                    () => RunConnectionLoopAsync(userId, _disposeCts.Token),
                    CancellationToken.None
                );

                var connected = await ready.Task.WaitAsync(ConnectTimeout, cancellationToken);
                return connected && IsConnected;
            }

            var currentReady = _readySignal;
            if (currentReady is null)
            {
                return IsConnected;
            }

            return await currentReady.Task.WaitAsync(ConnectTimeout, cancellationToken)
                && IsConnected;
        }
        catch (TimeoutException)
        {
            _logger.LogWarning(
                "Lavalink: узел {Host}:{Port} не прислал ready за {Timeout}",
                _options.Host,
                _options.Port,
                ConnectTimeout
            );
            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Отмена вызывающей стороной — как и остальные ошибки подключения, возвращаем false.
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Lavalink: не удалось подключиться к узлу {Host}:{Port}",
                _options.Host,
                _options.Port
            );
            return false;
        }
        finally
        {
            _connectGate.Release();
        }
    }

    public Task<bool> SendVoiceUpdateAsync(
        ulong guildId,
        string sessionId,
        string token,
        string endpoint,
        CancellationToken cancellationToken = default
    ) => SendVoiceUpdateAsync(guildId, 0, sessionId, token, endpoint, cancellationToken);

    public Task<bool> SendVoiceUpdateAsync(
        ulong guildId,
        ulong channelId,
        string sessionId,
        string token,
        string endpoint,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(token))
        {
            _logger.LogWarning("Lavalink: voice-сессия для guild {GuildId} неполная", guildId);
            return Task.FromResult(false);
        }

        if (channelId == 0)
        {
            _logger.LogWarning(
                "Lavalink: voice update для guild {GuildId} без channelId; узел 4.2+ (DAVE) его отклонит",
                guildId
            );
        }

        var payload = LavalinkProtocol.BuildVoiceStatePayload(
            sessionId,
            token,
            endpoint,
            channelId
        );
        return SendPlayerRequestAsync(
            guildId,
            HttpMethod.Patch,
            payload,
            "voiceUpdate",
            cancellationToken
        );
    }

    public async Task<string?> LoadTrackAsync(
        string url,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        try
        {
            var path = LavalinkProtocol.BuildLoadTracksPath(url);
            using var response = await _http.GetAsync(path, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Lavalink: loadtracks для {Url} вернул HTTP {StatusCode}",
                    url,
                    (int)response.StatusCode
                );
                return null;
            }

            var payload = await response.Content.ReadAsStringAsync(cancellationToken);
            var encoded = LavalinkProtocol.ExtractEncodedTrack(payload);
            if (string.IsNullOrWhiteSpace(encoded))
            {
                _logger.LogInformation("Lavalink: по запросу {Url} нет одиночного трека", url);
            }

            return encoded;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Отмена вызывающей стороной — штатный возврат null.
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Lavalink: ошибка загрузки трека {Url}", url);
            return null;
        }
    }

    public Task PlayAsync(
        ulong guildId,
        string encodedTrack,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(encodedTrack))
        {
            _logger.LogWarning("Lavalink: play для guild {GuildId} без encoded-трека", guildId);
            return Task.CompletedTask;
        }

        return SendPlayerRequestAsync(
            guildId,
            HttpMethod.Patch,
            LavalinkProtocol.BuildPlayPayload(encodedTrack),
            "play",
            cancellationToken
        );
    }

    public Task StopAsync(ulong guildId, CancellationToken cancellationToken = default) =>
        SendPlayerRequestAsync(
            guildId,
            HttpMethod.Patch,
            LavalinkProtocol.BuildStopPayload(),
            "stop",
            cancellationToken
        );

    public Task DestroyAsync(ulong guildId, CancellationToken cancellationToken = default) =>
        SendPlayerRequestAsync(guildId, HttpMethod.Delete, null, "destroy", cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _readySignal?.TrySetResult(false);
        await _disposeCts.CancelAsync();

        var loop = _connectionLoop;
        if (loop is not null)
        {
            try
            {
                await loop.WaitAsync(DisposeTimeout);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lavalink: цикл соединения не завершился штатно");
            }
        }

        _http.Dispose();
        _connectGate.Dispose();
        _playerGate.Dispose();
        _disposeCts.Dispose();
    }

    private async Task RunConnectionLoopAsync(string userId, CancellationToken cancellationToken)
    {
        var attempt = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            using var socket = new ClientWebSocket();
            try
            {
                ConfigureSocket(socket, userId);
                await socket.ConnectAsync(_websocketUri, cancellationToken);
                _socket = socket;
                attempt = 0;

                _logger.LogInformation("Lavalink: WebSocket подключён к {Uri}", _websocketUri);
                await ReceiveLoopAsync(socket, cancellationToken);
                _logger.LogInformation("Lavalink: соединение с узлом закрыто");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Остановка клиента при DisposeAsync.
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Lavalink: соединение с узлом {Host}:{Port} не установлено",
                    _options.Host,
                    _options.Port
                );
            }
            finally
            {
                _nodeSessionId = null;
                _socket = null;
                _readySignal?.TrySetResult(false);

                if (!cancellationToken.IsCancellationRequested)
                {
                    _readySignal = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously
                    );
                }
            }

            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            var delay = GetReconnectDelay(attempt++);
            _logger.LogInformation("Lavalink: переподключение через {Delay}", delay);
            try
            {
                await Task.Delay(delay, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Остановка клиента при DisposeAsync.
                break;
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogWarning(ex, "Lavalink: неожиданная отмена задержки переподключения");
                break;
            }
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[ReceiveBufferSize];
        using var message = new MemoryStream();

        while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            var result = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                cancellationToken
            );
            if (result.MessageType == WebSocketMessageType.Close)
            {
                _logger.LogInformation(
                    "Lavalink: узел закрыл WebSocket ({Status})",
                    result.CloseStatus
                );
                break;
            }

            if (result.MessageType != WebSocketMessageType.Text)
            {
                continue;
            }

            message.Write(buffer, 0, result.Count);
            if (!result.EndOfMessage)
            {
                continue;
            }

            var payload = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
            message.SetLength(0);
            HandleMessage(payload);
        }
    }

    private void HandleMessage(string payload)
    {
        var op = LavalinkProtocol.ReadOp(payload);

        // Диагностика входящего потока: без неё не видно, приходит ли событие
        // узла вообще и с каким type. Payload не пишется никогда — в нём могут
        // быть голосовые credentials и тексты фраз.
        _logger.LogDebug(
            "Lavalink: входящее сообщение op={Op} type={Type}",
            op,
            LavalinkProtocol.ReadEventType(payload)
        );

        if (string.Equals(op, "ready", StringComparison.Ordinal))
        {
            var nodeSessionId = LavalinkProtocol.ReadReadySessionId(payload);
            if (!string.IsNullOrWhiteSpace(nodeSessionId))
            {
                _nodeSessionId = nodeSessionId;
                _readySignal?.TrySetResult(true);
                _logger.LogInformation(
                    "Lavalink: узел готов, sessionId {SessionId}",
                    nodeSessionId
                );
                RaiseNodeReady(nodeSessionId);
                return;
            }
        }

        if (string.Equals(op, "event", StringComparison.Ordinal))
        {
            var trackEnd = LavalinkProtocol.ReadTrackEndEvent(payload);
            if (trackEnd is not null)
            {
                RaiseTrackEnded(trackEnd);
                return;
            }
        }
    }

    /// <summary>
    /// Подписчик не должен ронять приём сообщений: исключение в обработчике
    /// закрыло бы WebSocket и вызвало переподключение на ровном месте.
    /// </summary>
    private void RaiseNodeReady(string nodeSessionId)
    {
        try
        {
            NodeReady?.Invoke(nodeSessionId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lavalink: обработчик готовности узла завершился с ошибкой");
        }
    }

    /// <summary>См. <see cref="RaiseNodeReady"/>.</summary>
    private void RaiseTrackEnded(LavalinkTrackEndEvent trackEnd)
    {
        try
        {
            TrackEnded?.Invoke(trackEnd);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lavalink: обработчик окончания трека завершился с ошибкой");
        }
    }

    private void ConfigureSocket(ClientWebSocket socket, string userId)
    {
        if (!string.IsNullOrWhiteSpace(_options.Password))
        {
            socket.Options.SetRequestHeader("Authorization", _options.Password);
        }

        socket.Options.SetRequestHeader("User-Id", userId);
        socket.Options.SetRequestHeader(
            "Client-Name",
            string.IsNullOrWhiteSpace(_options.ClientName)
                ? "MARS.Discord/1.0"
                : _options.ClientName
        );
    }

    private async Task<bool> SendPlayerRequestAsync(
        ulong guildId,
        HttpMethod method,
        string? payload,
        string operation,
        CancellationToken cancellationToken
    )
    {
        var nodeSessionId = _nodeSessionId;
        if (guildId == 0 || string.IsNullOrWhiteSpace(nodeSessionId))
        {
            _logger.LogWarning(
                "Lavalink: {Operation} для guild {GuildId} пропущен — узел не готов",
                operation,
                guildId
            );
            return false;
        }

        try
        {
            await _playerGate.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Отмена вызывающей стороной — штатный возврат false.
            return false;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(
                ex,
                "Lavalink: неожиданная отмена ожидания player gate для guild {GuildId}",
                guildId
            );
            return false;
        }
        catch (ObjectDisposedException)
        {
            // Клиент уже освобождён (DisposeAsync) — запрос отправить нельзя.
            return false;
        }

        try
        {
            var path = LavalinkProtocol.BuildPlayerPath(nodeSessionId, guildId);
            using var request = new HttpRequestMessage(method, path);
            if (payload is not null)
            {
                request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
            }

            using var response = await _http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning(
                "Lavalink: {Operation} для guild {GuildId} вернул HTTP {StatusCode}: {Body}",
                operation,
                guildId,
                (int)response.StatusCode,
                TruncateForLog(body)
            );
            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Отмена вызывающей стороной — штатный возврат false.
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Lavalink: {Operation} для guild {GuildId} не выполнен",
                operation,
                guildId
            );
            return false;
        }
        finally
        {
            _playerGate.Release();
        }
    }

    /// <summary>
    /// Тело ответа узла обрезается: в запись попадает только начало, чтобы
    /// большой ответ не раздувал лог.
    /// </summary>
    private static string TruncateForLog(string body) =>
        body.Length <= MaxResponseBodyLogLength
            ? body
            : string.Concat(body.AsSpan(0, MaxResponseBodyLogLength), "…");

    private static TimeSpan GetReconnectDelay(int attempt)
    {
        var seconds = MinReconnectDelay.TotalSeconds * Math.Pow(2, Math.Min(attempt, 5));
        return TimeSpan.FromSeconds(Math.Min(seconds, MaxReconnectDelay.TotalSeconds));
    }

    private static string NormalizeHost(string? host)
    {
        var normalized = host?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return "localhost";
        }

        normalized = normalized.TrimEnd('/');
        foreach (var prefix in new[] { "http://", "https://", "ws://", "wss://" })
        {
            if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return normalized[prefix.Length..];
            }
        }

        return normalized;
    }

    private static bool IsSecureHost(string? host) =>
        host?.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true
        || host?.Trim().StartsWith("wss://", StringComparison.OrdinalIgnoreCase) == true;
}
