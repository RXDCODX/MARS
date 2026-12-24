namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Состояние cookies одного провайдера для yt-dlp.
/// </summary>
public sealed record CookieProviderStatusDto(
    string Provider,
    bool Configured,
    bool Active,
    string Source,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? VerifiedAt,
    string VerificationStatus,
    string? VerificationMessage,
    int CookieCount,
    IReadOnlyList<string> Domains,
    int Revision,
    bool EnvironmentFallbackConfigured,
    int ProbeTargetCount
);
