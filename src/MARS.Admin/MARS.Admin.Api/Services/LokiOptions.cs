namespace MARS.Admin.Api.Services;

/// <summary>
/// Настройки чтения журнала из Loki. Адрес по-прежнему резолвится в
/// <see cref="LokiLogQueryService"/> из окружения, поэтому секция целиком
/// опциональна: без неё действует дефолтный таймаут.
/// </summary>
public sealed class LokiOptions
{
    private const string SectionName = "Loki";

    /// <summary>Имя именованного HttpClient, которым пользуется сервис журнала.</summary>
    private const string HttpClientName = "Loki";

    private const int DefaultQueryTimeoutSeconds = 30;
    private const int MinQueryTimeoutSeconds = 1;
    private const int MaxQueryTimeoutSeconds = 300;

    /// <summary>Таймаут одного запроса к Loki в секундах.</summary>
    public int QueryTimeoutSeconds { get; set; } = DefaultQueryTimeoutSeconds;

    /// <summary>
    /// Таймаут с приведением к допустимому диапазону. Значение из окружения
    /// приходит строкой и может оказаться нулевым или отрицательным, а
    /// HttpClient отвергает неположительный Timeout только при первом запросе —
    /// уже после старта сервиса.
    /// </summary>
    public TimeSpan ResolveQueryTimeout() =>
        TimeSpan.FromSeconds(
            Math.Clamp(QueryTimeoutSeconds, MinQueryTimeoutSeconds, MaxQueryTimeoutSeconds)
        );
}
