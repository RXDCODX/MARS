namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Строка управляемых cookies в БД: только шифротекст и безопасные метаданные.
/// </summary>
public sealed record StoredManagedCookieJar(
    CookieProvider Provider,
    string EncryptedPayload,
    int Revision,
    int CookieCount,
    IReadOnlyList<string> Domains,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? VerifiedAtUtc,
    string VerificationStatus,
    string? VerificationMessage
);
