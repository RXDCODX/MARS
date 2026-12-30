using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Alerts.Application.TwitchMessages.VoiceActivation;

/// <summary>
/// Потребитель подтверждённой распознанной речи: активирует медиа-алерты по
/// ключевым словам.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class SpeechTranscriptCommittedListener(VoiceTriggerAlertDispatcher dispatcher)
    : MarsEventListener<SpeechTranscriptCommittedEvent>
{
    protected override async Task HandleCore(
        SpeechTranscriptCommittedEvent message,
        CancellationToken cancellationToken
    )
    {
        if (message is null || string.IsNullOrWhiteSpace(message.Text))
        {
            return;
        }

        await dispatcher.DispatchAsync(message, cancellationToken);
    }
}
