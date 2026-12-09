using MARS.Shared.Contracts.Messaging;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Публикация алерта в MARS.Alerts. Отдельный порт нужен, чтобы обработчик
/// проверялся без Wolverine и брокера.
/// </summary>
public interface IPyroAlertPublisher
{
    Task PublishAsync(PyroAlertRequested alert, CancellationToken cancellationToken = default);
}
