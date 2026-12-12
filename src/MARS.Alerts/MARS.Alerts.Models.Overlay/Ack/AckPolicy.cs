namespace MARS.Alerts.Models.Overlay.Ack;

/// <summary>
/// Параметры подтверждения для одного вызова оверлейного хаба.
/// </summary>
/// <remarks>
/// Значения дедлайнов передаются явно: механизм не угадывает длительность
/// события. Hello-video считает их из длительности медиа, остальные события
/// могут задать любое своё окно.
/// </remarks>
public sealed record AckPolicy
{
    /// <summary>
    /// Сколько ждать первый сигнал <c>started</c> после отправки. Ловит
    /// отсутствующий или занятый оверлей.
    /// </summary>
    public required TimeSpan Pickup { get; init; }

    /// <summary>
    /// Сколько ждать финальный результат после сигнала <c>started</c>.
    /// </summary>
    public required TimeSpan Playback { get; init; }

    /// <summary>
    /// Сколько всего попыток отправки делать, включая первую. Значение 1 —
    /// без повторов.
    /// </summary>
    public int MaxAttempts { get; init; } = 1;

    /// <summary>
    /// Готовый идентификатор корреляции. Задаётся, когда отправитель уже знает
    /// его сам (например, hello-video хранит его в своей таблице ожиданий).
    /// </summary>
    public Guid? CorrelationId { get; init; }
}
