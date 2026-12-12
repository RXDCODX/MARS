namespace MARS.Shared.Contracts.Alerts;

using MARS.MediaStorage.Models;
using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;

/// <summary>
/// Маркер события оверлейного хаба. Наследники — допустимые ветви конверта;
/// контроллер входа находит активную ветвь и сверяет тип payload с параметром
/// метода IAlertsHub по этому маркеру.
/// </summary>
public abstract class OverlayEventAbstract
{
    /// <summary>
    /// Сквозной идентификатор для подтверждения доставки и проигрывания.
    /// <see langword="null"/> — событие не требует ack, оверлей его не репортит.
    /// </summary>
    /// <remarks>
    /// Идентификатор живёт в конверте, а не в <c>MediaInfo.Id`: оверлей
    /// перезаписывает медиа-id случайным uuid перед рендером, и по нему
    /// сопоставить показ с отправкой нельзя.
    /// </remarks>
    public Guid? CorrelationId { get; set; }

    /// <summary>
    /// Окно, в течение которого оверлей обязан прислать финальный результат
    /// после старта показа, в миллисекундах. Задаётся отправителем явно.
    /// </summary>
    public int? AckTimeoutMs { get; set; }
}
