namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Список проблемных canary-треков провайдера для панели здоровья.
/// </summary>
public sealed record CookieTracksHealthDto(
    int TotalCount,
    IReadOnlyList<CookieProbeTargetHealthDto> Items
);
