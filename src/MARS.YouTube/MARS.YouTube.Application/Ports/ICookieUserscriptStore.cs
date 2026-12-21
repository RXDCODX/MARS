namespace MARS.YouTube.Application.Ports;

using MARS.YouTube.Application.Cookies;

/// <summary>
/// Хранилище ревизий редактируемого userscript.
/// </summary>
public interface ICookieUserscriptStore
{
    Task<UserscriptRevision?> GetActiveAsync(CancellationToken cancellationToken);

    Task<UserscriptRevision?> FindAsync(int revision, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserscriptRevision>> ListVisibleAsync(
        int keepUnpinned,
        CancellationToken cancellationToken
    );

    Task<UserscriptRevisionCreateResult> CreateAsync(
        string content,
        int sizeBytes,
        DateTimeOffset createdAtUtc,
        bool isPinned,
        int keepUnpinned,
        CancellationToken cancellationToken
    );

    Task<UserscriptRevision?> SetPinnedAsync(
        int revision,
        bool isPinned,
        CancellationToken cancellationToken
    );
}
