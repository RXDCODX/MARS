namespace MARS.TTS.Application.Ports;

public interface ITtsQueue
{
    /// <summary>Плеер заглушён общим mute.</summary>
    bool IsStopped { get; }

    /// <summary>Текущая громкость в диапазоне 0..2.</summary>
    double Volume { get; }

    Task EnqueueAsync(
        MARS.Shared.Contracts.Messaging.ChatEventMessageEvent message,
        CancellationToken cancellationToken = default
    );
    Task HandleDeletedAsync(string messageId, CancellationToken cancellationToken = default);
    Task SetMutedAsync(bool isMuted, double volume, CancellationToken cancellationToken = default);
    Task SetVolumeAsync(double volume, CancellationToken cancellationToken = default);
}
