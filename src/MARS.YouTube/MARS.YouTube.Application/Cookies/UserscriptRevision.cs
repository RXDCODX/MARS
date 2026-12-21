namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Сохранённая ревизия редактируемого userscript.
/// </summary>
public sealed record UserscriptRevision(
    int Revision,
    string Content,
    bool IsPinned,
    DateTimeOffset CreatedAtUtc,
    int SizeBytes
);
