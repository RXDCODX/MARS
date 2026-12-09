namespace MARS.Discord.Application.Models;

/// <summary>
/// Диагностика релея TTS в голосовой канал Discord.
/// </summary>
/// <remarks>
/// <see cref="IsVoiceRoutingEnabled" /> — итоговый флаг: цель в канале, бот вошёл
/// и voice-сессия передана Lavalink. Остальные поля объясняют, почему флаг
/// выключен: первые три — нештатные (инфраструктура), остальные — штатное
/// состояние бизнес-логики (цель или бот не в канале).
/// </remarks>
public sealed record TtsRelayStatus(
    bool IsVoiceRoutingEnabled,
    bool GatewayConnected,
    bool LavalinkConnected,
    bool TtsHubConnected,
    bool TargetUserInChannel,
    bool BotInChannel,
    string? LastError
);
