namespace MARS.Tekken.Application.Services;

/// <summary>Будит фоновый воркер при смене цели, интервала или ручном обновлении.</summary>
public sealed class TekkenPollSignal
{
    private readonly SemaphoreSlim _signal = new(0, 1);

    public void Notify()
    {
        if (_signal.CurrentCount == 0)
        {
            try
            {
                _signal.Release();
            }
            catch (SemaphoreFullException)
            {
                // Параллельный Notify уже разбудил воркер.
            }
        }
    }

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        await _signal.WaitAsync(timeout, cancellationToken);
    }
}
