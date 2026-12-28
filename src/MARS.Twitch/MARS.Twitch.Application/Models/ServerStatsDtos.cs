namespace MARS.Twitch.Application.Models;

public class ServerStatsResponse
{
    public double CpuUsagePercent { get; set; }
    public long MemoryWorkingSetBytes { get; set; }
    public long MemoryPrivateBytes { get; set; }
    public long MemoryGcHeapBytes { get; set; }
    public long MemoryTotalBytes { get; set; }
    public double UptimeSeconds { get; set; }
    public int ThreadCount { get; set; }
    public string OsVersion { get; set; } = string.Empty;
    public string RuntimeVersion { get; set; } = string.Empty;

    /// <summary>Версия сборки из релизного тега (без префикса v и метаданных sha).</summary>
    public string Version { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public int ProcessorCount { get; set; }
    public bool IsEventSubConnected { get; set; }
    public bool IsTwitchChatConnected { get; set; }
    public bool IsOwnerTokenValid { get; set; }
    public bool IsBotTokenValid { get; set; }
    public string? ActiveChatAccount { get; set; }
    public bool IsChatFallback { get; set; }

    /// <summary>Время последней завершённой активной проверки чата (UTC).</summary>
    public DateTimeOffset? TwitchChatLastProbeAtUtc { get; set; }

    /// <summary>Успешна ли последняя активная проверка чата.</summary>
    public bool? TwitchChatLastProbeSucceeded { get; set; }

    /// <summary>Санитизированный текст ошибки последней проверки чата.</summary>
    public string? TwitchChatLastProbeError { get; set; }

    /// <summary>Задержка подтверждения последней успешной проверки в миллисекундах.</summary>
    public int? TwitchChatLastProbeLatencyMs { get; set; }

    /// <summary>Время последнего входящего PING от Twitch (UTC).</summary>
    public DateTimeOffset? TwitchChatLastPingAtUtc { get; set; }

    public bool IsAudioControllerConnected { get; set; }
    public bool IsTtsServiceAvailable { get; set; }
    public bool IsTtsConnected { get; set; }
    public bool IsPuntoSwitcherEnabled { get; set; }
    public bool IsTtsFilterEnabled { get; set; }
    public bool IsDiscordTtsRelayEnabled { get; set; }
    public bool DiscordGatewayConnected { get; set; }
    public string? DiscordGatewayState { get; set; }
    public DateTimeOffset? DiscordGatewayLastConnectedAtUtc { get; set; }
    public DateTimeOffset? DiscordGatewayLastDisconnectedAtUtc { get; set; }
    public string? DiscordGatewayDisconnectReason { get; set; }
    public string? DiscordGatewayLastError { get; set; }
    public DateTimeOffset? DiscordGatewayLastHeartbeatAtUtc { get; set; }
    public int? DiscordGatewayLastHeartbeatLatencyMs { get; set; }
    public int DiscordGatewayReconnectAttempts { get; set; }
    public DateTimeOffset? DiscordGatewayNextReconnectAtUtc { get; set; }
    public bool DiscordHealthCheckConfigured { get; set; }
    public string? DiscordHealthCheckState { get; set; }
    public string? DiscordHealthCheckLastError { get; set; }
    public int? DiscordHealthCheckLastLatencyMs { get; set; }
    public bool LavalinkConnected { get; set; }
    public bool TtsHubConnected { get; set; }

    /// <summary>
    /// Причина состояния релея: <c>routing-active</c>, <c>target-not-in-channel</c>,
    /// <c>bot-not-in-channel</c>, <c>discord-gateway-down</c>,
    /// <c>lavalink-down</c>, <c>tts-hub-down</c>, <c>unknown</c>.
    /// </summary>
    public string? DiscordRelayState { get; set; }

    public DateTimeOffset GeneratedAtUtc { get; set; }
    public string? NearestWeddingAnniversaryName { get; set; }
    public DateTime? NearestWeddingAnniversaryDate { get; set; }
    public string? NearestWeddingAnniversaryUser { get; set; }
}
