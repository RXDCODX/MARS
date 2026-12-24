namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Наблюдаемое состояние userscript провайдера: heartbeat, версия скрипта,
/// последний client-log и последняя попытка синхронизации.
/// </summary>
public sealed record CookieUserscriptState(
    CookieProvider Provider,
    DateTimeOffset? LastSeenAtUtc,
    string? LastSeenKind,
    string? LoaderVersion,
    int? ScriptRevision,
    DateTimeOffset? LastClientLogAtUtc,
    string? LastClientLogLevel,
    string? LastClientLogAction,
    string? LastClientLogMessage,
    DateTimeOffset? LastSyncAtUtc,
    string? LastSyncOutcome,
    string? LastSyncMessage,
    int? LastSyncCookieCount,
    IReadOnlyList<string> LastSyncDomains,
    int? LastSyncRevision,
    int? LastSyncComparedJarRevision,
    bool? LastSyncMatchesJar
)
{
    public static CookieUserscriptState Empty(CookieProvider provider) =>
        new(
            provider,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            [],
            null,
            null,
            null
        );
}
