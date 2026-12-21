namespace MARS.YouTube.Application.Cookies;

using MARS.YouTube.Application.Ports;

/// <summary>
/// Хранилище журнала cookies по умолчанию, когда БД cookies не настроена.
/// </summary>
public sealed class UnconfiguredCookieEventStore : ICookieEventStore
{
    private const string Message = "Хранилище журнала cookies не настроено.";

    public Task AddAsync(CookieEventEntry entry, CancellationToken cancellationToken) =>
        Task.FromException(new InvalidOperationException(Message));

    public Task<IReadOnlyList<StoredCookieEvent>> QueryAsync(
        string? provider,
        string? source,
        int limit,
        CancellationToken cancellationToken
    ) =>
        Task.FromException<IReadOnlyList<StoredCookieEvent>>(
            new InvalidOperationException(Message)
        );
}
