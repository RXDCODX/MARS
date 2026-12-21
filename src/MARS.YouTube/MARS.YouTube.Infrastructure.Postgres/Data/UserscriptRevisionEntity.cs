namespace MARS.YouTube.Infrastructure.Postgres.Data;

/// <summary>
/// Сохранённая ревизия редактируемого userscript cookies.
/// </summary>
public sealed class UserscriptRevisionEntity
{
    public int Revision { get; set; }

    public string Content { get; set; } = string.Empty;

    public int SizeBytes { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public bool IsPinned { get; set; }
}
