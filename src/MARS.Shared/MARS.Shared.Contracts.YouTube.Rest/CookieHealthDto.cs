namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Сводное состояние здоровья cookies для панели управления.
/// </summary>
public sealed record CookieHealthDto(
    CookieProviderHealthDto[] Providers,
    bool DatabaseAvailable,
    string? DatabaseMessage
);
