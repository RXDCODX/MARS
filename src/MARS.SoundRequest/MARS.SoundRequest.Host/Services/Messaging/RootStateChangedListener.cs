using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.SoundRequest.Application.Services;

namespace MARS.SoundRequest.Host.Services.Messaging;

/// <summary>
/// Транслирует изменение темы SoundRequest из Admin в SignalR-хаб.
/// </summary>
public sealed class RootStateChangedListener(SoundRequestNotifier notifier)
    : MarsEventListener<RootStateChangedEvent>
{
    protected override async Task HandleCore(
        RootStateChangedEvent message,
        CancellationToken cancellationToken
    )
    {
        if (message is null || string.IsNullOrWhiteSpace(message.Name))
        {
            return;
        }

        await notifier.NotifyRootStateChangedAsync(
            message.Name,
            message.Value ?? string.Empty,
            message.ChangeKind ?? string.Empty
        );
    }
}
