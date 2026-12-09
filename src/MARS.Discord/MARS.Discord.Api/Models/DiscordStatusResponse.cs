using MARS.Discord.Application.Models;

namespace MARS.Discord.Api.Models;

/// <summary>
/// Состояние Discord: шлюз и релей TTS в голосовой канал.
/// </summary>
public sealed record DiscordStatusResponse(bool IsConnected, TtsRelayStatus TtsRelay);
