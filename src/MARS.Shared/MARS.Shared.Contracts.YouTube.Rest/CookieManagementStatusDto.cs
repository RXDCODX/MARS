namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Состояние управляемых cookies для всех провайдеров.
/// </summary>
public sealed record CookieManagementStatusDto(
    IReadOnlyList<CookieProviderStatusDto> Providers,
    bool DatabaseAvailable,
    string? DatabaseMessage
);
