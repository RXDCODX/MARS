namespace MARS.YouTube.Application.Ports;

using MARS.YouTube.Application.Cookies;

/// <summary>
/// Хранилище журнала событий cookies.
/// </summary>
public interface ICookieEventStore
{
    Task AddAsync(CookieEventEntry entry, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoredCookieEvent>> QueryAsync(
        string? provider,
        string? source,
        int limit,
        CancellationToken cancellationToken
    );
}
