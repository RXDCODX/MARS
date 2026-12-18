using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using TL;

namespace MARS.Telegram.Infrastructure.MTProto.BotService;

/// <summary>
/// Очередь обновлений между колбэком <c>UpdateManager</c> и обработчиками.
/// </summary>
/// <remarks>
/// <para>
/// <c>UpdateManager</c> с <c>reentrant: false</c> держит свой семафор, пока ждёт
/// возврата колбэка. Поэтому колбэк только кладёт обновление в очередь и сразу
/// завершается, а разбор идёт в отдельном воркере.
/// </para>
/// <para>
/// Воркер один: порядок доставки сохраняется, а метки прочтения не гоняются
/// между параллельными обработчиками.
/// </para>
/// </remarks>
internal sealed class TelegramUpdateQueue : IDisposable
{
    private readonly System.Threading.Channels.Channel<Update> _updates =
        System.Threading.Channels.Channel.CreateUnbounded<Update>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = false }
        );
    private readonly Func<Update, Task> _process;
    private readonly ILogger _logger;
    private readonly Action? _onHandled;
    private readonly Lock _stateLock = new();

    private TaskCompletionSource _idle = NewSignal();
    private Task? _worker;
    private int _outstanding;

    public TelegramUpdateQueue(Func<Update, Task> process, ILogger logger, Action? onHandled = null)
    {
        _process = process;
        _logger = logger;
        _onHandled = onHandled;
    }

    /// <summary>Число принятых, но ещё не разобранных обновлений.</summary>
    public int Outstanding
    {
        get
        {
            lock (_stateLock)
            {
                return _outstanding;
            }
        }
    }

    /// <summary>Запускает единственный воркер разбора очереди.</summary>
    public void Start()
    {
        lock (_stateLock)
        {
            _worker ??= Task.Run(ProcessAsync);
        }
    }

    /// <summary>
    /// Принимает обновление без ожидания обработки: этого требует семафор
    /// <c>UpdateManager</c>.
    /// </summary>
    public Task EnqueueAsync(Update update)
    {
        MarkAccepted();

        if (_updates.Writer.TryWrite(update))
        {
            return Task.CompletedTask;
        }

        MarkHandled();
        _logger.LogError(
            "Очередь обновлений Telegram закрыта: {UpdateType} не будет обработано",
            update?.GetType().Name
        );

        return Task.CompletedTask;
    }

    /// <summary>
    /// Ждёт, пока не останется принятых, но не разобранных обновлений.
    /// Возвращает <see langword="false"/>, если очередь не опустела за отведённое время.
    /// </summary>
    public async Task<bool> WaitIdleAsync(
        TimeSpan timeout,
        TimeProvider timeProvider,
        CancellationToken cancellationToken
    )
    {
        Task idle;
        lock (_stateLock)
        {
            if (_outstanding == 0)
            {
                return true;
            }

            idle = _idle.Task;
        }

        try
        {
            await idle.WaitAsync(timeout, timeProvider, cancellationToken);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    /// <summary>Закрывает приём новых обновлений.</summary>
    public void Complete() => _updates.Writer.TryComplete();

    /// <summary>Закрывает очередь и ждёт завершения воркера.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Complete();

        Task? worker;
        lock (_stateLock)
        {
            worker = _worker;
        }

        if (worker is null)
        {
            return;
        }

        try
        {
            await worker.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Остановка хоста не должна зависать из-за незавершённого обработчика.
        }
    }

    public void Dispose() => Complete();

    private static TaskCompletionSource NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private void MarkAccepted()
    {
        lock (_stateLock)
        {
            if (_outstanding++ == 0)
            {
                _idle = NewSignal();
            }
        }
    }

    private void MarkHandled()
    {
        lock (_stateLock)
        {
            _outstanding--;
            if (_outstanding == 0)
            {
                _idle.TrySetResult();
            }
        }
    }

    private async Task ProcessAsync()
    {
        try
        {
            await foreach (var update in _updates.Reader.ReadAllAsync())
            {
                try
                {
                    await _process(update);
                }
                catch (Exception e)
                {
                    _logger.LogError(
                        e,
                        "Ошибка обработки обновления Telegram {UpdateType}",
                        update?.GetType().Name
                    );
                }
                finally
                {
                    MarkHandled();
                }

                try
                {
                    _onHandled?.Invoke();
                }
                catch (Exception e)
                {
                    _logger.LogError(e, "Ошибка уведомления о разборе обновления Telegram");
                }
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Цикл обработки обновлений Telegram остановлен");
        }
    }
}
