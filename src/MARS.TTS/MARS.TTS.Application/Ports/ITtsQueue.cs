namespace MARS.TTS.Application.Ports;

public interface ITtsQueue
{
    Task EnqueueAsync(
        MARS.Shared.Contracts.Messaging.ChatEventMessageEvent message,
        CancellationToken cancellationToken = default
    );
    Task HandleDeletedAsync(string messageId, CancellationToken cancellationToken = default);
    Task SetMutedAsync(bool isMuted, double volume, CancellationToken cancellationToken = default);
    Task SetVolumeAsync(double volume, CancellationToken cancellationToken = default);
}
