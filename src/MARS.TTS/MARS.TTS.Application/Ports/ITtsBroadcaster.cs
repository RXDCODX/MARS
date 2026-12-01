namespace MARS.TTS.Application.Ports;

public interface ITtsBroadcaster
{
    Task BroadcastAudioReadyAsync(
        string id,
        string messageId,
        byte[] wav,
        int sampleRate,
        int durationMs,
        object user,
        string text,
        CancellationToken cancellationToken = default
    );
    Task BroadcastStateChangedAsync(
        bool isStopped,
        double volume,
        CancellationToken cancellationToken = default
    );
    Task BroadcastStoppedAsync(CancellationToken cancellationToken = default);
}
