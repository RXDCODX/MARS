namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Состояние одного провайдера в памяти сервиса.
/// </summary>
public sealed record ManagedCookieProviderState(
    CookieProvider Provider,
    bool HasManagedJar,
    bool IsDecryptable,
    int Revision,
    int CookieCount,
    IReadOnlyList<string> Domains,
    DateTimeOffset? UpdatedAtUtc,
    DateTimeOffset? VerifiedAtUtc,
    string VerificationStatus,
    string? VerificationMessage
)
{
    public static ManagedCookieProviderState Empty(CookieProvider provider) =>
        new(provider, false, false, 0, 0, [], null, null, "never", null);
}
