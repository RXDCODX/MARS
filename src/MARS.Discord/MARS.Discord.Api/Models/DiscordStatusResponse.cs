using MARS.Discord.Application.Models;

namespace MARS.Discord.Api.Models;

/// <summary>
/// Состояние Discord: шлюз, диагностика его подключения и релей TTS в голосовой
/// канал. Новые поля добавлены без изменения прежней формы ответа.
/// </summary>
public sealed record DiscordStatusResponse(bool IsConnected, TtsRelayStatus TtsRelay)
{
    public DiscordGatewayConnectionState State { get; init; } =
        DiscordGatewayConnectionState.Disconnected;
    public DateTimeOffset? LastConnectedAtUtc { get; init; }
    public DateTimeOffset? LastDisconnectedAtUtc { get; init; }
    public string? DisconnectReason { get; init; }
    public string? LastError { get; init; }
    public DateTimeOffset? LastHeartbeatAtUtc { get; init; }
    public int? LastHeartbeatLatencyMs { get; init; }
    public int ReconnectAttempts { get; init; }
    public DateTimeOffset? NextReconnectAtUtc { get; init; }

    public bool HealthCheckConfigured { get; init; }
    public string? HealthCheckChannelId { get; init; }
    public DiscordHealthProbeState HealthCheckState { get; init; } =
        DiscordHealthProbeState.Disabled;
    public DateTimeOffset? HealthCheckLastRunAtUtc { get; init; }
    public DateTimeOffset? HealthCheckLastSuccessAtUtc { get; init; }
    public int? HealthCheckLastLatencyMs { get; init; }
    public DateTimeOffset? HealthCheckNextRunAtUtc { get; init; }
    public int HealthCheckConsecutiveFailures { get; init; }
    public string? HealthCheckLastError { get; init; }
}
