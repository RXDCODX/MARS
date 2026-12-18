using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace MARS.Telegram.Infrastructure.MTProto.BotService;

/// <summary>
/// Фоновый цикл сохранения состояния потока обновлений и выгрузки пиров.
/// </summary>
/// <remarks>
/// <para>
/// <c>UpdateManager.State</c> синхронно ждёт свой семафор, который менеджер
/// держит, пока ждёт колбэк обновления. Поэтому состояние читается только
/// здесь, вне колбэка, и сохраняется, когда очередь обновлений пуста: иначе
/// снимок ушёл бы вперёд ещё не обработанных сообщений.
/// </para>
/// <para>
/// Записи идут одним потоком: параллельных сохранений и гонки за строку
/// состояния нет. Заявки на сохранение и флаш пиров неблокирующие.
/// </para>
/// </remarks>
internal sealed class TelegramUpdatesStateSaver : IDisposable
{
    private readonly TimeSpan _interval;
    private readonly TimeProvider _timeProvider;
    private readonly Func<bool> _hasPendingUpdates;
    private readonly Func<string?> _serializeState;
    private readonly Func<string, CancellationToken, Task> _persistStateAsync;
    private readonly Func<CancellationToken, Task> _flushPeersAsync;
    private readonly ILogger _logger;
    private readonly Channel<Command> _commands = Channel.CreateUnbounded<Command>(
        new UnboundedChannelOptions { SingleReader = true }
    );
    private readonly Lock _startLock = new();
    private readonly CancellationTokenSource _stopping = new();

    private Task? _loop;
    private DateTimeOffset _lastSave = DateTimeOffset.MinValue;
    private bool _dirty;
    private int _debounceRequested;

    public TelegramUpdatesStateSaver(
        TimeSpan interval,
        TimeProvider timeProvider,
        Func<bool> hasPendingUpdates,
        Func<string?> serializeState,
        Func<string, CancellationToken, Task> persistStateAsync,
        Func<CancellationToken, Task> flushPeersAsync,
        ILogger logger
    )
    {
        _interval = interval;
        _timeProvider = timeProvider;
        _hasPendingUpdates = hasPendingUpdates;
        _serializeState = serializeState;
        _persistStateAsync = persistStateAsync;
        _flushPeersAsync = flushPeersAsync;
        _logger = logger;
    }

    /// <summary>Запускает фоновый цикл.</summary>
    public void Start()
    {
        lock (_startLock)
        {
            _loop ??= Task.Run(() => RunAsync(_stopping.Token));
        }
    }

    /// <summary>
    /// Отмечает обработанное обновление: сохранить состояние по истечении
    /// интервала, когда очередь опустеет. Не блокирует воркер обновлений.
    /// </summary>
    public void RequestSave()
    {
        if (Interlocked.Exchange(ref _debounceRequested, 1) == 0)
        {
            _commands.Writer.TryWrite(new Command(CommandKind.Debounce, null));
        }
    }

    /// <summary>
    /// Просит сохранить состояние сейчас, если очередь пуста. Для обрыва
    /// подключения: обработчик события не должен ждать семафор менеджера.
    /// </summary>
    public void RequestForceSave() =>
        _commands.Writer.TryWrite(new Command(CommandKind.Force, null));

    /// <summary>
    /// То же немедленное сохранение, но с ожиданием результата: нужно
    /// остановке хоста, чтобы финальный снимок гарантированно записался.
    /// </summary>
    public async Task<bool> ForceSaveAsync(CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        if (!_commands.Writer.TryWrite(new Command(CommandKind.Force, completion)))
        {
            return false;
        }

        return await completion.Task.WaitAsync(cancellationToken);
    }

    /// <summary>Останавливает фоновый цикл; незавершённое сохранение не ждёт.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Cancel();

        Task? loop;
        lock (_startLock)
        {
            loop = _loop;
        }

        if (loop is null)
        {
            return;
        }

        try
        {
            await loop.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Цикл мог застрять на _sem.Wait() внутри State; ждать его вечно нельзя.
        }
    }

    /// <summary>Отменяет цикл без ожидания: для Dispose, который не блокирует.</summary>
    public void Cancel()
    {
        try
        {
            _stopping.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Цикл уже завершён и освободил токен.
        }
    }

    public void Dispose() => Cancel();

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = _timeProvider.CreateTimer(
            static state => ((TelegramUpdatesStateSaver)state!).OnTimer(),
            this,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan
        );

        try
        {
            while (await _commands.Reader.WaitToReadAsync(cancellationToken))
            {
                while (_commands.Reader.TryRead(out var command))
                {
                    switch (command.Kind)
                    {
                        case CommandKind.Debounce:
                            Interlocked.Exchange(ref _debounceRequested, 0);
                            _dirty = true;
                            if (IsIdle() && IsDue())
                            {
                                await TrySaveAsync(cancellationToken);
                            }
                            break;

                        case CommandKind.Force:
                            var saved = IsIdle() && await TrySaveAsync(cancellationToken);
                            command.Completion?.TrySetResult(saved);
                            break;

                        case CommandKind.Timer:
                            if (_dirty && IsIdle() && IsDue())
                            {
                                await TrySaveAsync(cancellationToken);
                            }
                            break;
                    }

                    UpdateTimer(timer);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Штатная остановка.
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Цикл сохранения состояния Telegram остановлен ошибкой");
        }
    }

    private bool IsIdle() => !_hasPendingUpdates();

    private bool IsDue() => _timeProvider.GetUtcNow() >= _lastSave + _interval;

    private void OnTimer() => _commands.Writer.TryWrite(new Command(CommandKind.Timer, null));

    private void UpdateTimer(ITimer timer)
    {
        if (!_dirty || !IsIdle())
        {
            timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        var remaining = _lastSave + _interval - _timeProvider.GetUtcNow();

        timer.Change(
            remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero,
            Timeout.InfiniteTimeSpan
        );
    }

    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        var saved = false;

        try
        {
            var json = _serializeState();
            if (json is not null)
            {
                await _persistStateAsync(json, cancellationToken);
                _lastSave = _timeProvider.GetUtcNow();
                saved = true;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Не удалось сохранить состояние потока обновлений Telegram");
        }

        _dirty = false;

        try
        {
            await _flushPeersAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Не удалось выгрузить реестр пиров Telegram");
        }

        return saved;
    }

    private enum CommandKind
    {
        Debounce,
        Force,
        Timer,
    }

    private readonly record struct Command(
        CommandKind Kind,
        TaskCompletionSource<bool>? Completion
    );
}
