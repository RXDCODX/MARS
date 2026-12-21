namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Документ userscript провайдера: активный или конкретная сохранённая ревизия.
/// </summary>
public sealed record CookieUserscriptDocumentDto(
    int Revision,
    string Content,
    bool IsBuiltin,
    bool IsPinned,
    DateTimeOffset? UpdatedAtUtc,
    int SizeBytes
);
