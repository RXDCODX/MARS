namespace MARS.Twitch.Infrastructure.Services.ServerStats;

/// <summary>
/// Ответ MARS.Discord на <c>GET /api/Discord/status</c>. Диагностические поля
/// добавлены с значениями по умолчанию, чтобы старый ответ без них разбирался.
/// </summary>
public sealed record DiscordStatus(
    bool IsConnected,
    DiscordRelayStatus? TtsRelay,
    string? State = null,
    DateTimeOffset? LastConnectedAtUtc = null,
    DateTimeOffset? LastDisconnectedAtUtc = null,
    string? DisconnectReason = null,
    string? LastError = null,
    DateTimeOffset? LastHeartbeatAtUtc = null,
    int? LastHeartbeatLatencyMs = null,
    int ReconnectAttempts = 0,
    DateTimeOffset? NextReconnectAtUtc = null,
    bool HealthCheckConfigured = false,
    string? HealthCheckChannelId = null,
    string? HealthCheckState = null,
    DateTimeOffset? HealthCheckLastRunAtUtc = null,
    DateTimeOffset? HealthCheckLastSuccessAtUtc = null,
    int? HealthCheckLastLatencyMs = null,
    DateTimeOffset? HealthCheckNextRunAtUtc = null,
    int HealthCheckConsecutiveFailures = 0,
    string? HealthCheckLastError = null
);
