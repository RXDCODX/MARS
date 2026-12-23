using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using MARS.TTS.Application.Ports;
using Microsoft.Extensions.Logging;

namespace MARS.TTS.Infrastructure.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TtsRewardInputChatMessageListener(
    ITtsQueue queue,
    ILogger<TtsRewardInputChatMessageListener> logger
) : MarsEventListener<RewardInputChatMessageEvent>
{
    protected override Task HandleCore(
        RewardInputChatMessageEvent message,
        CancellationToken cancellationToken
    )
    {
        if (message?.Message is null)
        {
            logger.LogWarning("TTS received empty reward-input message, skipping");
            return Task.CompletedTask;
        }

        logger.LogInformation(
            "TTS received reward-input message {MessageId} from {UserName}",
            message.Message.Id,
            message.Message.UserName
        );
        return queue.EnqueueAsync(message.Message, cancellationToken);
    }
}
