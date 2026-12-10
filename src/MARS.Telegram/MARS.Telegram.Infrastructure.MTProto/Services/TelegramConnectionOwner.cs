using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Infrastructure.MTProto.Services;

/// <summary>
/// Владеет одним подключением к Telegram: вход, повторы, проба живости и
/// единственное событие смены состояния.
/// </summary>
/// <remarks>
/// <para>
/// Раньше каждый потребитель получал клиент один раз и держал его у себя.
/// <c>ReLoginAsync</c> при этом заменял экземпляр, а старая ссылка молча
/// указывала на удалённый клиент: обновления в неё больше не приходили, и
/// пересылка «работала» вхолостую до перезапуска службы. Теперь экземпляр один
/// на всех, замена видна подписчикам, а недоступный Telegram не запускает
/// потребителей вовсе.
/// </para>
/// <para>
/// Владелец общий для пользовательского клиента и бота: цикл одинаковый, а
/// различаются только вход и проба. Проба — делегат, а не ещё один интерфейс:
/// владельцу нужны лишь <see cref="IDisposable.Dispose"/> и один лёгкий запрос
/// к Telegram, поэтому клиенты не обязаны реализовывать общий контракт.
/// </para>
/// <para>
/// Ошибки входа делятся на две группы. Сетевые и прокси-ошибки повторяются с
/// экспоненциальной паузой. Ошибки авторизации (нужен код, сессия отозвана)
/// повторять бессмысленно: состояние <see cref="TelegramConnectionState.AwaitingAuth"/>
/// ждёт <see cref="ReconnectAsync"/> или присланный код.
/// </para>
/// </remarks>
public sealed class TelegramConnectionOwner<TClient>
    where TClient : class, IDisposable
{
    private enum WakeResult
    {
        Woken,
        Timeout,
        Cancelled,
    }

    private readonly ILogger<TelegramConnectionOwner<TClient>> _logger;
    private readonly TelegramConnectionOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly Func<CancellationToken, Task<TClient>> _login;
    private readonly Func<Exception, bool> _isAuthorizationError;
    private readonly Func<TClient, CancellationToken, Task> _probe;

    private readonly object _sync = new();
    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly CancellationTokenSource _stopping = new();

    private TaskCompletionSource _connected = NewSignal();
    private TaskCompletionSource? _reconnect;
    private Task? _loop;
    private TClient? _client;
    private TelegramConnectionState _state = TelegramConnectionState.Disconnected;
    private Exception? _serveFailure;
    private Exception? _lastFailure;
    private bool _authRequired;
    private int _failures;
    private string? _lastFailureMessage;
    private bool _started;
    private bool _stopped;

    public TelegramConnectionOwner(
        ILogger<TelegramConnectionOwner<TClient>> logger,
        IOptions<TelegramConnectionOptions> options,
        TimeProvider timeProvider,
        Func<CancellationToken, Task<TClient>> login,
        Func<Exception, bool> isAuthorizationError,
        Func<TClient, CancellationToken, Task> probe
    )
    {
        _logger = logger;
        _options = options.Value;
        _timeProvider = timeProvider;
        _login = login;
        _isAuthorizationError = isAuthorizationError;
        _probe = probe;
    }

    /// <summary>Текущее состояние подключения.</summary>
    public TelegramConnectionState State
    {
        get
        {
            lock (_sync)
            {
                return _state;
            }
        }
    }

    /// <summary>
    /// Последняя ошибка подключения. Нужна статусу: состояние «отключён» без
    /// причины ничего не объясняет тому, кто смотрит на панель.
    /// </summary>
    public Exception? LastFailure
    {
        get
        {
            lock (_sync)
            {
                return _lastFailure;
            }
        }
    }

    /// <summary>
    /// Смена состояния. Обработчики синхронные: тяжёлую работу подписчик уводит в
    /// свою задачу, иначе медленный догон истории задержал бы переподключение.
    /// </summary>
    public event Action<TelegramConnectionState, TClient?>? StateChanged;

    /// <summary>Запускает цикл подключения. Повторный вызов ничего не делает.</summary>
    public void Start()
    {
        lock (_sync)
        {
            if (_started)
            {
                return;
            }

            _started = true;
            _loop = Task.Run(() => RunAsync(_stopping.Token), CancellationToken.None);
        }
    }

    /// <summary>Останавливает цикл и освобождает клиента.</summary>
    public async Task StopAsync()
    {
        lock (_sync)
        {
            if (_stopped)
            {
                return;
            }

            _stopped = true;
        }

        if (!_stopping.IsCancellationRequested)
        {
            _stopping.Cancel();
        }

        Task? loop;
        lock (_sync)
        {
            loop = _loop;
        }

        var loopFinished = true;

        if (loop is not null)
        {
            try
            {
                // Остановка не должна зависеть от того, ответил ли Telegram на
                // оборванный вход: хост обязан завершиться и без ответа.
                await loop.WaitAsync(TimeSpan.FromSeconds(10));
            }
            catch (TimeoutException)
            {
                loopFinished = false;
                _logger.LogWarning("Цикл подключения к Telegram не завершился за 10 секунд");
            }
            catch (OperationCanceledException)
            {
                // Остановка — ожидаемое завершение цикла.
            }
        }

        DisposeClient();
        CompleteReconnect(
            TakeReconnect(),
            new OperationCanceledException("Подключение остановлено")
        );

        if (loopFinished)
        {
            _wake.Dispose();
            _stopping.Dispose();
        }
    }

    /// <summary>
    /// Ждёт, пока клиент войдёт в Telegram, и отдаёт общий экземпляр. Пока
    /// подключения нет, метод не возвращается: потребитель просто не работает.
    /// </summary>
    public async Task<TClient> WaitForClientAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task signal;
            lock (_sync)
            {
                if (_state == TelegramConnectionState.Connected && _client is { } client)
                {
                    return client;
                }

                signal = _connected.Task;
            }

            await signal.WaitAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Ждёт клиента, который заменил упавший. Нужен повторам отправки: после
    /// сообщения о сбое нельзя отправлять на том же экземпляре — он и есть мёртвый.
    /// </summary>
    public async Task<TClient> WaitForNewClientAsync(
        TClient failed,
        CancellationToken cancellationToken
    )
    {
        while (true)
        {
            Task signal;
            lock (_sync)
            {
                if (
                    _state == TelegramConnectionState.Connected
                    && _client is { } client
                    && !ReferenceEquals(client, failed)
                )
                {
                    return client;
                }

                signal = _connected.Task;
            }

            await signal.WaitAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Сообщает, что вызов уже подключённого клиента упал. Сетевой сбой
    /// переподключает сразу, авторизационный — переводит в ожидание входа.
    /// </summary>
    public void NotifyOperationFailed(Exception exception)
    {
        lock (_sync)
        {
            if (_client is null)
            {
                return;
            }

            _serveFailure ??= exception;
        }

        Wake();
    }

    /// <summary>
    /// Принудительный вход заново: сбрасывает текущего клиента, паузу и ожидание
    /// кода. Возвращает ошибку последней попытки, чтобы её увидел вызывающий.
    /// </summary>
    public async Task ReconnectAsync(CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        TaskCompletionSource? previous;

        lock (_sync)
        {
            previous = _reconnect;
            _reconnect = completion;
            _authRequired = false;
            _failures = 0;
            _state = TelegramConnectionState.Connecting;
        }

        previous?.TrySetCanceled();
        Wake();

        await completion.Task.WaitAsync(cancellationToken);
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await RunLoopAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Штатная остановка: StopAsync сам освобождает клиента и ожидания.
        }
        catch (Exception exception)
        {
            FailLoop(exception);
        }
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TClient? client;
            bool authRequired;
            lock (_sync)
            {
                client = _client;
                authRequired = _authRequired;
            }

            if (client is null)
            {
                if (authRequired)
                {
                    if (await WaitForWakeAsync(null, cancellationToken) == WakeResult.Cancelled)
                    {
                        break;
                    }

                    continue;
                }

                var request = TakeReconnect();
                TClient connected;
                try
                {
                    connected = await _login(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    CompleteReconnect(request, new OperationCanceledException(cancellationToken));
                    break;
                }
                catch (Exception exception)
                {
                    HandleLoginFailure(exception, request);
                    TimeSpan? pause = _isAuthorizationError(exception)
                        ? null
                        : ConnectionRetryDelay.Compute(_failures++, _options);

                    if (await WaitForWakeAsync(pause, cancellationToken) == WakeResult.Cancelled)
                    {
                        break;
                    }

                    continue;
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    connected.Dispose();
                    CompleteReconnect(request, new OperationCanceledException(cancellationToken));
                    break;
                }

                lock (_sync)
                {
                    _client = connected;
                    _state = TelegramConnectionState.Connected;
                    _failures = 0;
                    _lastFailureMessage = null;
                    _lastFailure = null;
                }

                SignalConnected();
                RaiseStateChanged(TelegramConnectionState.Connected, connected);
                CompleteReconnect(request, null);
                // Вход мог прийтись на середину чужого ReLogin — его ожидание тоже
                // закрываем результатом этой же попытки.
                CompleteReconnect(TakeReconnect(), null);
                continue;
            }

            var wake = await WaitForWakeAsync(ProbeInterval(), cancellationToken);
            if (wake == WakeResult.Cancelled)
            {
                break;
            }

            if (HasPendingReconnect())
            {
                DisposeCurrent(TelegramConnectionState.Connecting);
                continue;
            }

            Exception? failure;
            TClient? current;
            lock (_sync)
            {
                failure = _serveFailure;
                _serveFailure = null;
                current = _client;
            }

            if (failure is not null)
            {
                HandleConnectionFailure(failure);
                continue;
            }

            if (wake == WakeResult.Timeout && current is not null)
            {
                try
                {
                    await ProbeAsync(current, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    HandleConnectionFailure(exception);
                }
            }
        }
    }

    /// <summary>
    /// Проба живости с ограничением по времени. Клиент библиотеки не принимает
    /// токен, поэтому ограничение — ожидание результата: зависший запрос не
    /// должен оставлять владельца в уверенности, что транспорт жив.
    /// </summary>
    private async Task ProbeAsync(TClient client, CancellationToken cancellationToken)
    {
        var seconds = _options.ProbeTimeoutSeconds;

        if (seconds <= 0)
        {
            await _probe(client, cancellationToken);

            return;
        }

        await _probe(client, cancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(seconds), _timeProvider, cancellationToken);
    }

    /// <summary>
    /// Завершает цикл после необработанной ошибки. Без этого задача умирала
    /// молча: состояние оставалось <see cref="TelegramConnectionState.Connected"/>,
    /// а <see cref="WaitForClientAsync"/> ждал вечно.
    /// </summary>
    private void FailLoop(Exception exception)
    {
        DisposeCurrent(TelegramConnectionState.Disconnected);

        _logger.LogError(
            exception,
            "Цикл подключения к Telegram остановлен необработанной ошибкой: {Message}",
            exception.Message
        );

        CompleteReconnect(TakeReconnect(), exception);

        TaskCompletionSource signal;
        lock (_sync)
        {
            signal = _connected;
        }

        signal.TrySetException(
            new InvalidOperationException(
                "Цикл подключения к Telegram остановлен после необработанной ошибки. "
                    + "Подключение не восстановится без перезапуска службы.",
                exception
            )
        );
    }

    private void HandleLoginFailure(Exception exception, TaskCompletionSource? request)
    {
        var authorization = _isAuthorizationError(exception);

        lock (_sync)
        {
            _lastFailure = exception;
        }

        SetState(
            authorization
                ? TelegramConnectionState.AwaitingAuth
                : TelegramConnectionState.Disconnected,
            null
        );
        CompleteReconnect(request, exception);
        CompleteReconnect(TakeReconnect(), exception);
        LogFailure(exception, authorization);
    }

    private void HandleConnectionFailure(Exception exception)
    {
        var authorization = _isAuthorizationError(exception);
        TClient? client;
        TelegramConnectionState state;

        lock (_sync)
        {
            client = _client;
            _client = null;
            _serveFailure = null;
            _authRequired = authorization;
            _failures = 0;
            _lastFailure = exception;
            _state = authorization
                ? TelegramConnectionState.AwaitingAuth
                : TelegramConnectionState.Disconnected;
            state = _state;
        }

        client?.Dispose();
        LogFailure(exception, authorization);
        RaiseStateChanged(state, null);
    }

    private void DisposeCurrent(TelegramConnectionState state)
    {
        TClient? client;

        lock (_sync)
        {
            client = _client;
            _client = null;
            _serveFailure = null;
            _authRequired = false;
            _state = state;
        }

        client?.Dispose();
        RaiseStateChanged(state, null);
    }

    private void SetState(TelegramConnectionState state, TClient? client)
    {
        lock (_sync)
        {
            _state = state;
            _authRequired = state == TelegramConnectionState.AwaitingAuth;
        }

        RaiseStateChanged(state, client);
    }

    private TimeSpan? ProbeInterval()
    {
        var seconds = _options.ProbeIntervalSeconds;

        return seconds > 0 ? TimeSpan.FromSeconds(seconds) : null;
    }

    private async Task<WakeResult> WaitForWakeAsync(
        TimeSpan? delay,
        CancellationToken cancellationToken
    )
    {
        using var timeout = delay is { } value
            ? new CancellationTokenSource(value, _timeProvider)
            : null;
        using var linked = timeout is null
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            await _wake.WaitAsync(linked.Token);

            return WakeResult.Woken;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return WakeResult.Cancelled;
        }
        catch (OperationCanceledException)
        {
            return WakeResult.Timeout;
        }
    }

    private void Wake()
    {
        try
        {
            if (_wake.CurrentCount == 0)
            {
                _wake.Release();
            }
        }
        catch (SemaphoreFullException)
        {
            // Разбудить уже разбудили — второй сигнал не нужен.
        }
    }

    private bool HasPendingReconnect()
    {
        lock (_sync)
        {
            return _reconnect is not null;
        }
    }

    private TaskCompletionSource? TakeReconnect()
    {
        lock (_sync)
        {
            var request = _reconnect;
            _reconnect = null;

            return request;
        }
    }

    private static void CompleteReconnect(TaskCompletionSource? completion, Exception? error)
    {
        if (completion is null)
        {
            return;
        }

        if (error is null)
        {
            completion.TrySetResult();
        }
        else
        {
            completion.TrySetException(error);
        }
    }

    private void SignalConnected()
    {
        TaskCompletionSource signal;
        lock (_sync)
        {
            signal = _connected;
            _connected = NewSignal();
        }

        signal.TrySetResult();
    }

    private void RaiseStateChanged(TelegramConnectionState state, TClient? client)
    {
        var handlers = StateChanged;
        if (handlers is null)
        {
            return;
        }

        foreach (
            var handler in handlers
                .GetInvocationList()
                .Cast<Action<TelegramConnectionState, TClient?>>()
        )
        {
            try
            {
                handler(state, client);
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Подписчик состояния подключения упал при переходе {State}",
                    state
                );
            }
        }
    }

    private void LogFailure(Exception exception, bool authorization)
    {
        lock (_sync)
        {
            if (_lastFailureMessage == exception.Message)
            {
                _logger.LogDebug(exception, "Повторная ошибка подключения к Telegram");

                return;
            }

            _lastFailureMessage = exception.Message;
        }

        if (authorization)
        {
            _logger.LogWarning(
                exception,
                "Telegram требует повторной авторизации: {Message}",
                exception.Message
            );
        }
        else
        {
            _logger.LogError(
                exception,
                "Не удалось подключиться к Telegram: {Message}",
                exception.Message
            );
        }
    }

    private void DisposeClient()
    {
        TClient? client;
        lock (_sync)
        {
            client = _client;
            _client = null;
        }

        client?.Dispose();
    }

    private static TaskCompletionSource NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
