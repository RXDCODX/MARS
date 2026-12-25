namespace MARS.Discord.Infrastructure.Services.Gateway;

/// <summary>
/// Сигнал с версией под lock: ожидающий читает версию до проверки условия и
/// ждёт только её изменения, иначе событие между проверкой и захватом TCS
/// терялось бы до таймаута.
/// </summary>
internal sealed class DiscordGatewaySignal
{
    private readonly Lock _lock = new();
    private long _version;
    private TaskCompletionSource _signal = NewSignal();

    public long Version
    {
        get
        {
            lock (_lock)
            {
                return _version;
            }
        }
    }

    public void Signal()
    {
        TaskCompletionSource signal;
        lock (_lock)
        {
            _version++;
            signal = _signal;
            _signal = NewSignal();
        }

        signal.TrySetResult();
    }

    public async Task WaitAsync(
        long observedVersion,
        TimeSpan timeout,
        TimeProvider timeProvider,
        CancellationToken cancellationToken
    )
    {
        Task signal;
        lock (_lock)
        {
            if (_version != observedVersion)
            {
                return;
            }

            signal = _signal.Task;
        }

        using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var delayTask = Task.Delay(timeout, timeProvider, waitCts.Token);
        await Task.WhenAny(signal, delayTask);
        await waitCts.CancelAsync();
        cancellationToken.ThrowIfCancellationRequested();
    }

    private static TaskCompletionSource NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
