namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Доступность одного GM_* права в браузере userscript.
/// </summary>
public sealed record CookieUserscriptCapabilityDto(string Key, bool Available);
