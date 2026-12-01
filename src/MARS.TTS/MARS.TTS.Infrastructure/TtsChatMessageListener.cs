using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.TTS.Application.Ports;

namespace MARS.TTS.Infrastructure.Services;

public sealed class TtsChatMessageListener(ITtsQueue queue) : MarsEventListener<ChatEventMessageEvent>
{
    public override Task Handle(ChatEventMessageEvent message, CancellationToken cancellationToken)
        => queue.EnqueueAsync(message, cancellationToken);
}

public sealed class TtsChatMessageDeletedListener(ITtsQueue queue) : MarsEventListener<ChatMessageDeletedEvent>
{
    public override Task Handle(ChatMessageDeletedEvent message, CancellationToken cancellationToken)
        => queue.HandleDeletedAsync(message.MessageId, cancellationToken);
}
