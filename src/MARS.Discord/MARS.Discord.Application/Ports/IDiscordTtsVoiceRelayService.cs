namespace MARS.Discord.Application.Ports;

/// <summary>
/// Проигрывает озвученный TTS звук в голосовом канале Discord через Lavalink.
/// </summary>
public interface IDiscordTtsVoiceRelayService
{
    /// <summary>
    /// Маршрутизация включена: заданный пользователь находится в заданном
    /// голосовом канале, бот вошёл в него, а voice-сессия передана Lavalink.
    /// </summary>
    bool IsVoiceRoutingEnabled { get; }
}
