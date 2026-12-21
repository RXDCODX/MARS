namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Хранилище зашифрованных управляемых cookies. Его недоступность не должна
/// ронять сервис: вызывающие стороны переводят ошибку в fallback-состояние.
/// </summary>
public interface IManagedCookieStore
{
    Task EnsureReadyAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Application.Cookies.StoredManagedCookieJar>> LoadAllAsync(
        CancellationToken cancellationToken
    );

    Task<Application.Cookies.StoredManagedCookieJar> SaveAsync(
        Application.Cookies.NewManagedCookieJar jar,
        CancellationToken cancellationToken
    );

    Task<Application.Cookies.StoredManagedCookieJar?> TryUpdateVerificationAsync(
        string provider,
        int expectedRevision,
        string verificationStatus,
        string? verificationMessage,
        DateTimeOffset? verifiedAtUtc,
        CancellationToken cancellationToken
    );

    Task<bool> DeleteAsync(
        string provider,
        int? expectedRevision,
        CancellationToken cancellationToken
    );
}
