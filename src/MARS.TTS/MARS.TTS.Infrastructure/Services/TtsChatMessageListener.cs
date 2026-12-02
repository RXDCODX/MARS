using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.TTS.Application.Ports;

namespace MARS.TTS.Infrastructure.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TtsChatMessageListener(ITtsQueue queue)
    : MarsEventListener<ChatEventMessageEvent>
{
    public override Task Handle(
        ChatEventMessageEvent message,
        CancellationToken cancellationToken
    ) => queue.EnqueueAsync(message, cancellationToken);
}
