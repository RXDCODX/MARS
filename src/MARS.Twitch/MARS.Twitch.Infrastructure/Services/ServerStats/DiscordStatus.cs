namespace MARS.Twitch.Infrastructure.Services.ServerStats;

/// <summary>
/// Ответ MARS.Discord на <c>GET /api/Discord/status</c>.
/// </summary>
public sealed record DiscordStatus(bool IsConnected, DiscordRelayStatus? TtsRelay);
