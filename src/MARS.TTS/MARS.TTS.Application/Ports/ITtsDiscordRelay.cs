namespace MARS.TTS.Application.Ports;

/// <summary>
/// Передаёт озвученную фразу в голосовой канал Discord.
/// </summary>
public interface ITtsDiscordRelay
{
    /// <summary>
    /// Отправляет WAV в Discord. Возврат означает только приём запроса:
    /// воспроизведение идёт на стороне Discord, а ошибки доставки не должны
    /// влиять на обычное воспроизведение TTS.
    /// </summary>
    Task RelayAsync(byte[] wav, string text, CancellationToken cancellationToken = default);
}
