namespace MARS.YouTube.Infrastructure.Postgres.Data;

/// <summary>
/// Наблюдаемое состояние userscript провайдера: heartbeat, версия, последний
/// client-log и последняя синхронизация.
/// </summary>
public sealed class CookieUserscriptStateEntity
{
    public string Provider { get; set; } = string.Empty;

    public DateTime? LastSeenAtUtc { get; set; }

    public string? LastSeenKind { get; set; }

    public string? LoaderVersion { get; set; }

    public int? ScriptRevision { get; set; }

    public DateTime? LastClientLogAtUtc { get; set; }

    public string? LastClientLogLevel { get; set; }

    public string? LastClientLogAction { get; set; }

    public string? LastClientLogMessage { get; set; }

    public DateTime? LastSyncAtUtc { get; set; }

    public string? LastSyncOutcome { get; set; }

    public string? LastSyncMessage { get; set; }

    public int? LastSyncCookieCount { get; set; }

    public string? LastSyncDomains { get; set; }

    public int? LastSyncRevision { get; set; }

    public int? LastSyncComparedJarRevision { get; set; }

    public bool? LastSyncMatchesJar { get; set; }

    public string? Capabilities { get; set; }

    public DateTime? CapabilitiesUpdatedAtUtc { get; set; }

    public DateTime? SyncRequestedAtUtc { get; set; }

    public DateTime? PingRequestedAtUtc { get; set; }
}
