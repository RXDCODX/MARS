namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Метаданные сохранённой ревизии userscript без её содержимого.
/// </summary>
public sealed record CookieUserscriptRevisionDto(
    int Revision,
    bool IsPinned,
    bool IsActive,
    int SizeBytes,
    DateTimeOffset CreatedAtUtc
);
