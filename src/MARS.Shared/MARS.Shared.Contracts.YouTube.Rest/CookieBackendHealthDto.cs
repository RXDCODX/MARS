namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Состояние сохранённого сервером набора cookies провайдера.
/// </summary>
public sealed record CookieBackendHealthDto(
    bool Configured,
    bool Active,
    string Source,
    bool EnvironmentFallbackConfigured,
    int CookieCount,
    IReadOnlyList<string> Domains,
    int Revision,
    DateTimeOffset? UpdatedAtUtc,
    DateTimeOffset? VerifiedAtUtc,
    string VerificationStatus,
    string? VerificationMessage
);
