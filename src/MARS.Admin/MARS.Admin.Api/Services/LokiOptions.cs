namespace MARS.Admin.Api.Services;

/// <summary>
/// Настройки чтения журнала из Loki. Адрес по-прежнему резолвится в
/// <see cref="LokiLogQueryService"/> из окружения, поэтому секция целиком
/// опциональна: без неё действует дефолтный таймаут.
/// </summary>
public sealed class LokiOptions
{
    public const string SectionName = "Loki";

    /// <summary>Имя именованного HttpClient, которым пользуется сервис журнала.</summary>
    public const string HttpClientName = "Loki";

    public const int DefaultQueryTimeoutSeconds = 30;
    public const int MinQueryTimeoutSeconds = 1;
    public const int MaxQueryTimeoutSeconds = 300;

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
