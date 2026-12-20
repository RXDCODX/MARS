using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Хранилище по умолчанию, когда строка подключения к БД cookies не настроена.
/// Возвращает недоступность, чтобы сервис работал на резервном файле без падения.
/// </summary>
public sealed class UnconfiguredManagedCookieStore : IManagedCookieStore
{
    private const string Message = "Хранилище управляемых cookies не настроено.";

    public Task EnsureReadyAsync(CancellationToken cancellationToken) =>
        Task.FromException(new InvalidOperationException(Message));

    public Task<IReadOnlyList<StoredManagedCookieJar>> LoadAllAsync(
        CancellationToken cancellationToken
    ) =>
        Task.FromException<IReadOnlyList<StoredManagedCookieJar>>(
            new InvalidOperationException(Message)
        );

    public Task<StoredManagedCookieJar> SaveAsync(
        NewManagedCookieJar jar,
        CancellationToken cancellationToken
    ) => Task.FromException<StoredManagedCookieJar>(new InvalidOperationException(Message));

    public Task<StoredManagedCookieJar?> TryUpdateVerificationAsync(
        string provider,
        int expectedRevision,
        string verificationStatus,
        string? verificationMessage,
        DateTimeOffset? verifiedAtUtc,
        CancellationToken cancellationToken
    ) => Task.FromException<StoredManagedCookieJar?>(new InvalidOperationException(Message));

    public Task<bool> DeleteAsync(
        string provider,
        int? expectedRevision,
        CancellationToken cancellationToken
    ) => Task.FromException<bool>(new InvalidOperationException(Message));
}
