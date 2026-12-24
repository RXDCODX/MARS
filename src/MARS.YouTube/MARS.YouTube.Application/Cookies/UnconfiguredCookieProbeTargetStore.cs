namespace MARS.YouTube.Application.Cookies;

using MARS.YouTube.Application.Ports;

/// <summary>
/// Хранилище canary-целей cookies по умолчанию, когда БД cookies не настроена.
/// </summary>
public sealed class UnconfiguredCookieProbeTargetStore : ICookieProbeTargetStore
{
    private const string Message = "Хранилище canary-целей cookies не настроено.";

    public Task RecordFailureAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset failedAtUtc,
        CancellationToken cancellationToken
    ) => Task.FromException(new InvalidOperationException(Message));

    public Task<IReadOnlyList<CookieProbeTarget>> GetForProbeAsync(
        CookieProvider provider,
        int limit,
        CancellationToken cancellationToken
    ) =>
        Task.FromException<IReadOnlyList<CookieProbeTarget>>(
            new InvalidOperationException(Message)
        );

    public Task MarkCheckedAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset checkedAtUtc,
        CancellationToken cancellationToken
    ) => Task.FromException(new InvalidOperationException(Message));

    public Task RecordCheckResultAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset checkedAtUtc,
        CookieProbeOutcome outcome,
        string? message,
        CancellationToken cancellationToken
    ) => Task.FromException(new InvalidOperationException(Message));

    public Task<IReadOnlyList<CookieProbeTarget>> GetAllAsync(
        CookieProvider provider,
        CancellationToken cancellationToken
    ) =>
        Task.FromException<IReadOnlyList<CookieProbeTarget>>(
            new InvalidOperationException(Message)
        );

    public Task RemoveAsync(
        CookieProvider provider,
        string target,
        CancellationToken cancellationToken
    ) => Task.FromException(new InvalidOperationException(Message));

    public Task<IReadOnlyDictionary<CookieProvider, int>> GetCountsAsync(
        CancellationToken cancellationToken
    ) =>
        Task.FromException<IReadOnlyDictionary<CookieProvider, int>>(
            new InvalidOperationException(Message)
        );
}
