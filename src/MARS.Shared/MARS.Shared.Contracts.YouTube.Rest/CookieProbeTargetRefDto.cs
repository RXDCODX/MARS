namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Безопасное отображение цели проверки без query, fragment и userinfo.
/// </summary>
public sealed record CookieProbeTargetRefDto(string Label, string? SafeUrl);
