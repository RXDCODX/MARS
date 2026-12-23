using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Observability.Telemetry;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Platform.Infrastructure.RabbitMq;

/// <summary>
/// Типизированная базовая реализация Listener.
/// Конкретный обработчик наследуется от закрытого MarsEventListener&lt;TMessage&gt;,
/// поэтому тип сообщения задаётся один раз через контракт IMarsMessageListener&lt;TMessage&gt;.
/// </summary>
public abstract class MarsEventListener<TMessage>
    : IMarsEventListener<TMessage>,
        IMarsMessageListener<TMessage>,
        IMarsListener
    where TMessage : IMarsEventMessage
{
    /// <summary>
    /// Единая точка входа Wolverine для всех MARS-событий: считает прочитанные
    /// сообщения и ошибки консьюмера, затем отдаёт сообщение обработчику.
    /// </summary>
    public async Task Handle(TMessage message, CancellationToken cancellationToken)
    {
        var listener = new KeyValuePair<string, object?>("listener", GetType().Name);

        try
        {
            await HandleCore(message, cancellationToken);
        }
        catch
        {
            MarsMetrics.RabbitMqConsumerErrors.Add(1, listener);
            throw;
        }
        finally
        {
            MarsMetrics.RabbitMqConsumed.Add(1, listener);
        }
    }

    protected abstract Task HandleCore(TMessage message, CancellationToken cancellationToken);
}
