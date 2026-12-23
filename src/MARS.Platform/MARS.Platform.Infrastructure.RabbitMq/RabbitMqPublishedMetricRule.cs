using System.Collections.Generic;
using MARS.Platform.Infrastructure.Observability.Telemetry;
using MARS.Shared.Contracts.Messaging;
using Wolverine;

namespace MARS.Platform.Infrastructure.RabbitMq;

/// <summary>
/// Считает исходящие MARS-события для панели RabbitMQ на дашборде.
/// </summary>
/// <remarks>
/// С Wolverine публикация живёт внутри транспорта, и центральной точки
/// «сообщение ушло» в коде сервисов нет. <see cref="IEnvelopeRule"/> из
/// <c>WolverineOptions.MetadataRules</c> применяется к каждому исходящему
/// конверту, поэтому это единственное место, где счётчик видит все публикации
/// сразу, а не только явные вызовы <c>IMessageBus.PublishAsync</c>.
/// </remarks>
internal sealed class RabbitMqPublishedMetricRule : IEnvelopeRule
{
    public void Modify(Envelope envelope)
    {
        if (envelope.Message is not IMarsEventMessage)
        {
            return;
        }

        MarsMetrics.RabbitMqPublished.Add(
            1,
            new KeyValuePair<string, object?>(
                "exchange",
                MarsMessageNaming.ExchangeNameFor(envelope.Message.GetType())
            ),
            new KeyValuePair<string, object?>(
                "routing_key",
                envelope.Destination?.ToString() ?? string.Empty
            )
        );
    }
}
