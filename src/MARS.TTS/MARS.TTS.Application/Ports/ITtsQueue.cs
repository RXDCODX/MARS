namespace MARS.TTS.Application.Ports;

public interface ITtsQueue
{
    Task EnqueueAsync(MARS.Shared.Contracts.Messaging.ChatEventMessageEvent message, CancellationToken cancellationToken = default);
    Task HandleDeletedAsync(string messageId, CancellationToken cancellationToken = default);
    Task SetMutedAsync(bool isMuted, double volume, CancellationToken cancellationToken = default);
    Task SetVolumeAsync(double volume, CancellationToken cancellationToken = default);
}

public interface ITtsBroadcaster
{
    Task BroadcastAudioReadyAsync(string id, string messageId, byte[] wav, int sampleRate, int durationMs, object user, string text, CancellationToken cancellationToken = default);
    Task BroadcastStateChangedAsync(bool isStopped, double volume, CancellationToken cancellationToken = default);
    Task BroadcastStoppedAsync(CancellationToken cancellationToken = default);
}
