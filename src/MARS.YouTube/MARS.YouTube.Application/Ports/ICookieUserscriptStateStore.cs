using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Хранилище наблюдаемого состояния userscript и последней синхронизации.
/// </summary>
public interface ICookieUserscriptStateStore
{
    Task<IReadOnlyList<CookieUserscriptState>> GetAllAsync(CancellationToken cancellationToken);

    Task RecordHeartbeatAsync(
        CookieProvider provider,
        DateTimeOffset seenAtUtc,
        string kind,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    );

    Task RecordClientLogAsync(
        CookieProvider provider,
        DateTimeOffset occurredAtUtc,
        string level,
        string action,
        string message,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    );

    Task RecordVersionAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    );

    Task RecordVersionAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        DateTimeOffset observedAtUtc,
        CancellationToken cancellationToken
    );

    Task RecordSyncAsync(CookieSyncAttempt attempt, CancellationToken cancellationToken);

    Task RecordUserscriptHeartbeatAsync(
        CookieProvider provider,
        DateTimeOffset seenAtUtc,
        string kind,
        string? loaderVersion,
        int? scriptRevision,
        IReadOnlyList<string>? capabilities,
        CancellationToken cancellationToken
    );

    Task RequestSyncAsync(
        CookieProvider provider,
        DateTimeOffset requestedAtUtc,
        CancellationToken cancellationToken
    );

    Task RequestPingAsync(
        CookieProvider provider,
        DateTimeOffset requestedAtUtc,
        CancellationToken cancellationToken
    );
}
