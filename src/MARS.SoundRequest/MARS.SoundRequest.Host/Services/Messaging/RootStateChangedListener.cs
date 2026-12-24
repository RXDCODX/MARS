using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.SoundRequest.Application.Services;

namespace MARS.SoundRequest.Host.Services.Messaging;

/// <summary>
/// Транслирует изменение константы SoundRequest из Admin в SignalR-хаб.
/// </summary>
public sealed class RootStateChangedListener(SoundRequestNotifier notifier)
    : MarsEventListener<ConstantOverrideChangedEvent>
{
    protected override async Task HandleCore(
        ConstantOverrideChangedEvent message,
        CancellationToken cancellationToken
    )
    {
        if (message is null || string.IsNullOrWhiteSpace(message.Key))
        {
            return;
        }

        await notifier.NotifyRootStateChangedAsync(
            message.Key,
            message.Value ?? string.Empty,
            message.ChangeKind ?? string.Empty
        );
    }
}
