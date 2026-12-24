using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Хранилище наблюдаемого состояния userscript по умолчанию без БД cookies.
/// </summary>
public sealed class UnconfiguredCookieUserscriptStateStore : ICookieUserscriptStateStore
{
    private const string Message = "Хранилище состояния userscript cookies не настроено.";

    public Task<IReadOnlyList<CookieUserscriptState>> GetAllAsync(
        CancellationToken cancellationToken
    ) => Task.FromException<IReadOnlyList<CookieUserscriptState>>(NotConfigured());

    public Task RecordHeartbeatAsync(
        CookieProvider provider,
        DateTimeOffset seenAtUtc,
        string kind,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    ) => Task.FromException(NotConfigured());

    public Task RecordClientLogAsync(
        CookieProvider provider,
        DateTimeOffset occurredAtUtc,
        string level,
        string action,
        string message,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    ) => Task.FromException(NotConfigured());

    public Task RecordVersionAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    ) => Task.FromException(NotConfigured());

    public Task RecordVersionAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        DateTimeOffset observedAtUtc,
        CancellationToken cancellationToken
    ) => Task.FromException(NotConfigured());

    public Task RecordSyncAsync(CookieSyncAttempt attempt, CancellationToken cancellationToken) =>
        Task.FromException(NotConfigured());

    public Task RecordUserscriptHeartbeatAsync(
        CookieProvider provider,
        DateTimeOffset seenAtUtc,
        string kind,
        string? loaderVersion,
        int? scriptRevision,
        IReadOnlyList<string>? capabilities,
        CancellationToken cancellationToken
    ) => Task.FromException(NotConfigured());

    public Task RequestSyncAsync(
        CookieProvider provider,
        DateTimeOffset requestedAtUtc,
        CancellationToken cancellationToken
    ) => Task.FromException(NotConfigured());

    public Task RequestPingAsync(
        CookieProvider provider,
        DateTimeOffset requestedAtUtc,
        CancellationToken cancellationToken
    ) => Task.FromException(NotConfigured());

    private static InvalidOperationException NotConfigured() => new(Message);
}
