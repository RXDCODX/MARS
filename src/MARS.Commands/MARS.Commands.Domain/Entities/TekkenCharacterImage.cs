namespace MARS.Commands.Domain.Entities;

/// <summary>
/// Портрет персонажа, сохранённый в PostgreSQL при синхронизации ростера.
/// </summary>
public sealed class TekkenCharacterImage
{
    public string CharacterSlug { get; set; } = string.Empty;
    public TekkenCharacter? Character { get; set; }
    public byte[] Bytes { get; set; } = [];
    public string ContentType { get; set; } = "image/png";
    public string SourceUrl { get; set; } = string.Empty;
    public string ETag { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
