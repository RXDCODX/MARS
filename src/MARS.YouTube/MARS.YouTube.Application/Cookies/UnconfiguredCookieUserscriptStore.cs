namespace MARS.YouTube.Application.Cookies;

using MARS.YouTube.Application.Ports;

/// <summary>
/// Хранилище ревизий userscript по умолчанию, когда БД cookies не настроена.
/// </summary>
public sealed class UnconfiguredCookieUserscriptStore : ICookieUserscriptStore
{
    private const string Message = "Хранилище userscript не настроено.";

    public Task<UserscriptRevision?> GetActiveAsync(CancellationToken cancellationToken) =>
        Task.FromException<UserscriptRevision?>(new InvalidOperationException(Message));

    public Task<UserscriptRevision?> FindAsync(int revision, CancellationToken cancellationToken) =>
        Task.FromException<UserscriptRevision?>(new InvalidOperationException(Message));

    public Task<IReadOnlyList<UserscriptRevision>> ListVisibleAsync(
        int keepUnpinned,
        CancellationToken cancellationToken
    ) =>
        Task.FromException<IReadOnlyList<UserscriptRevision>>(
            new InvalidOperationException(Message)
        );

    public Task<UserscriptRevisionCreateResult> CreateAsync(
        string content,
        int sizeBytes,
        DateTimeOffset createdAtUtc,
        bool isPinned,
        int keepUnpinned,
        CancellationToken cancellationToken
    ) => Task.FromException<UserscriptRevisionCreateResult>(new InvalidOperationException(Message));

    public Task<UserscriptRevision?> SetPinnedAsync(
        int revision,
        bool isPinned,
        CancellationToken cancellationToken
    ) => Task.FromException<UserscriptRevision?>(new InvalidOperationException(Message));
}
