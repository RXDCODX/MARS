namespace MARS.Discord.Application.Models;

/// <summary>
/// Диагностический снимок gateway Discord: состояние, последние события и
/// параметры переподключения. Обновляется атомарно и безопасен для чтения из API.
/// </summary>
public sealed record DiscordGatewayStatusSnapshot(
    DiscordGatewayConnectionState State,
    bool IsConnected,
    DateTimeOffset? LastConnectedAtUtc,
    DateTimeOffset? LastDisconnectedAtUtc,
    string? LastDisconnectReason,
    string? LastError,
    DateTimeOffset? LastHeartbeatAtUtc,
    int? LastHeartbeatLatencyMs,
    int ReconnectAttempts,
    DateTimeOffset? NextReconnectAtUtc
);
