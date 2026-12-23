using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.TTS.Application.Ports;
using Microsoft.Extensions.Logging;

namespace MARS.TTS.Infrastructure.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TtsChatMessageListener(ITtsQueue queue, ILogger<TtsChatMessageListener> logger)
    : MarsEventListener<ChatEventMessageEvent>
{
    protected override Task HandleCore(
        ChatEventMessageEvent message,
        CancellationToken cancellationToken
    )
    {
        logger.LogInformation(
            "TTS received chat message {MessageId} from {UserName}",
            message.Id,
            message.UserName
        );
        return queue.EnqueueAsync(message, cancellationToken);
    }
}
