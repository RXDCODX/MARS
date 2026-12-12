using MARS.Shared.Contracts.Messaging;

namespace MARS.Alerts.Models.Overlay.Ack;

/// <summary>
/// Публикация итога проигрывания в шину.
/// </summary>
/// <remarks>
/// Интерфейс отделяет трекер от транспорта: слой Presentation не имеет права
/// ссылаться на RabbitMQ, а реализация живёт в Application, где эта
/// зависимость уже разрешена.
/// </remarks>
public interface IAckOutcomePublisher
{
    /// <summary>Публикует итог доставки и проигрывания.</summary>
    Task PublishAsync(
        OverlayPlaybackReportedEvent outcome,
        CancellationToken cancellationToken = default
    );
}
