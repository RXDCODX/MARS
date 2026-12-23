using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.TTS.Application.Ports;

namespace MARS.TTS.Infrastructure.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TtsChatMessageDeletedListener(ITtsQueue queue)
    : MarsEventListener<ChatMessageDeletedEvent>
{
    protected override Task HandleCore(
        ChatMessageDeletedEvent message,
        CancellationToken cancellationToken
    ) => queue.HandleDeletedAsync(message.MessageId, cancellationToken);
}
