namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Запрос закрепления или открепления ревизии userscript.
/// </summary>
public sealed record CookieUserscriptPinRequest(bool Pinned);
