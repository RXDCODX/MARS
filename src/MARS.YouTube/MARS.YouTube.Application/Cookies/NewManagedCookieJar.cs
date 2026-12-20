namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Черновик замены управляемых cookies провайдера.
/// </summary>
public sealed record NewManagedCookieJar(
    CookieProvider Provider,
    string EncryptedPayload,
    int CookieCount,
    IReadOnlyList<string> Domains,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? VerifiedAtUtc,
    string VerificationStatus,
    string? VerificationMessage
);
