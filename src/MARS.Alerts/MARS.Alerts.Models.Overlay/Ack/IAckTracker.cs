namespace MARS.Alerts.Models.Overlay.Ack;

/// <summary>
/// Реестр ожидаемых подтверждений оверлея и известных designated-подключений.
/// </summary>
/// <remarks>
/// Состояние живёт в памяти процесса MARS.Alerts: подтверждение приходит в тот
/// же процесс, который отправил событие, поэтому переживать рестарт ожиданию
/// не нужно. Потерянные при рестарте ожидания закрывает владелец бизнес-правила
/// (MARS.Twitch) по собственному дедлайну.
/// </remarks>
public interface IAckTracker
{
    /// <summary>
    /// Регистрирует ожидание и запускает дедлайн первого сигнала.
    /// </summary>
    /// <param name="correlationId">Идентификатор, уже проставленный в событии.</param>
    /// <param name="eventName">Имя метода хаба для журнала и итогового события.</param>
    /// <param name="policy">Дедлайны и число попыток.</param>
    /// <param name="primaryConnections">Designated-подключения на момент отправки.</param>
    /// <param name="redeliver">Повторная отправка того же события с тем же id.</param>
    /// <returns>
    /// <see langword="false"/>, если designated-подключений нет: отправлять
    /// событие бессмысленно, итог уже опубликован как провал.
    /// </returns>
    bool Register(
        Guid correlationId,
        string eventName,
        AckPolicy policy,
        IReadOnlyCollection<string> primaryConnections,
        Func<Task> redeliver
    );

    /// <summary>Оверлей сообщил, что показ начался; pickup-дедлайн снимается.</summary>
    void Started(Guid correlationId, string connectionId);

    /// <summary>Оверлей сообщил финальный результат показа.</summary>
    void Completed(Guid correlationId, string connectionId, bool success, string? error);

    /// <summary>Итог без ожидания: событие не может быть показано.</summary>
    Task Fail(Guid correlationId, string eventName, string error);

    /// <summary>Отправка не удалась: ожидание закрывается провалом.</summary>
    void Abort(Guid correlationId, string reason);

    /// <summary>Designated-подключение отключилось: его ожидания закрываются.</summary>
    void AbortConnection(string connectionId, string reason);

    /// <summary>Подключение объявило себя designated.</summary>
    void RegisterPrimaryConnection(string connectionId);

    /// <summary>Подключение больше не designated.</summary>
    void UnregisterPrimaryConnection(string connectionId);

    /// <summary>Можно ли принимать подтверждения от подключения.</summary>
    bool IsPrimaryConnection(string connectionId);

    /// <summary>Снимок designated-подключений на текущий момент.</summary>
    IReadOnlyCollection<string> SnapshotPrimaryConnections();
}
