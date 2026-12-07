namespace MARS.Discord.Application.Ports;

/// <summary>
/// Проигрывает озвученный TTS звук в голосовом канале Discord.
/// </summary>
public interface IDiscordTtsVoiceRelayService
{
    /// <summary>
    /// Маршрутизация включена: заданный пользователь находится в заданном
    /// голосовом канале и бот к нему подключён.
    /// </summary>
    bool IsVoiceRoutingEnabled { get; }

    /// <summary>
    /// Ставит готовый PCM в очередь воспроизведения.
    /// </summary>
    /// <remarks>
    /// Возврат означает только приём фрагмента: воспроизведение идёт
    /// последовательно в фоне. При выключенной маршрутизации фрагмент
    /// отбрасывается без ошибки — TTS не должен зависеть от голосового канала.
    /// </remarks>
    Task HandleRelayedAudioAsync(
        byte[] pcmAudio,
        int sampleRate,
        int channels,
        string text,
        CancellationToken cancellationToken = default
    );
}
