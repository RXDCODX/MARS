namespace MARS.Shared.Contracts.Messaging;

/// <summary>
/// Итог доставки и проигрывания события оверлея.
/// </summary>
/// <remarks>
/// Направление: <c>ИЗ MARS.Alerts => В MARS.Twitch</c>. Публикуется трекером
/// подтверждений MARS.Alerts, когда designated-оверлей прислал финальный
/// результат либо истёк дедлайн всех попыток.
/// </remarks>
public sealed class OverlayPlaybackReportedEvent : IMarsEventMessage
{
    /// <summary>Идентификатор, с которым событие ушло в оверлей.</summary>
    public Guid CorrelationId { get; set; }

    /// <summary>Имя метода хаба, которым отправлялось событие (например, <c>Alert</c>).</summary>
    public string EventName { get; set; } = string.Empty;

    /// <summary><see langword="true"/> — показ дошёл до конца без ошибок.</summary>
    public bool Success { get; set; }

    /// <summary>Причина провала: таймаут, ошибка плеера, отсутствие оверлея.</summary>
    public string? Error { get; set; }

    /// <summary>Сколько попыток отправки было сделано.</summary>
    public int Attempts { get; set; }

    /// <summary>Момент фиксации итога.</summary>
    public DateTime ReportedAt { get; set; } = DateTime.UtcNow;
}
