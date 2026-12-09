namespace MARS.Twitch.Infrastructure.Services.ServerStats;

/// <summary>
/// Состояние релея TTS в голосовом канале Discord, как его отдаёт MARS.Discord.
/// </summary>
public sealed record DiscordRelayStatus(
    bool IsVoiceRoutingEnabled,
    bool GatewayConnected,
    bool LavalinkConnected,
    bool TtsHubConnected,
    bool TargetUserInChannel,
    bool BotInChannel,
    string? LastError
);
