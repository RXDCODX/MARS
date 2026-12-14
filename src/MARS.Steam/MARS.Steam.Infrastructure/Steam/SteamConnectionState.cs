namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Состояние подключения к Steam, общее для фонового цикла и health check.
/// </summary>
/// <remarks>
/// Отозванный токен — не падение сервиса: процесс остаётся живым, отвечает на
/// REST и хаб, а health переходит в degraded, чтобы UI показал причину.
/// </remarks>
public sealed class SteamConnectionState
{
    private readonly Lock _gate = new();

    private string? _lastError;

    public string? LastError
    {
        get
        {
            lock (_gate)
            {
                return _lastError;
            }
        }
    }

    public bool Connected { get; set; }

    public DateTimeOffset? LastLogonAt { get; set; }

    public void ReportLoggedOn()
    {
        lock (_gate)
        {
            _lastError = null;
        }

        Connected = true;
        LastLogonAt = DateTimeOffset.UtcNow;
    }

    public void ReportFailure(string error)
    {
        lock (_gate)
        {
            _lastError = error;
        }

        Connected = false;
    }

    public void ReportDisconnected() => Connected = false;
}
