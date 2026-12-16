namespace MARS.Commands.Domain.Entities;

/// <summary>
/// Персонаж Tekken 8 из ростера Okizeme. <see cref="Slug"/> и <see cref="Name"/>
/// задаются источником истины, а <see cref="LastSyncedAtUtc"/> отмечает, когда
/// для персонажа последний раз загружался мувлист.
/// </summary>
public sealed class TekkenCharacter
{
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? PageUrl { get; set; }
    public string? ImageUrl { get; set; }
    public DateTimeOffset LastSyncedAtUtc { get; set; }
    public List<TekkenMove> Moves { get; set; } = [];
}
