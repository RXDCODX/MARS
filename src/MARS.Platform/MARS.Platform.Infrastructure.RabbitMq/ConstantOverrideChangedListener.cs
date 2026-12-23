using System.Threading;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Platform.Infrastructure.RabbitMq;

/// <summary>
/// Применяет изменение константы, опубликованное Admin, без перезапуска.
/// </summary>
public sealed class ConstantOverrideChangedListener(IConstantsOverrideApplier applier)
    : MarsEventListener<ConstantOverrideChangedEvent>
{
    protected override Task HandleCore(
        ConstantOverrideChangedEvent message,
        CancellationToken cancellationToken
    )
    {
        applier.Apply(message.Key, message.Value, message.ChangeKind);
        return Task.CompletedTask;
    }
}
