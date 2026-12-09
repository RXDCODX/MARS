using MARS.Discord.Application.Models;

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

    /// <summary>
    /// Снимок состояния релея для панели: итоговый флаг и причины, почему он
    /// выключен.
    /// </summary>
    TtsRelayStatus GetStatus();
}
