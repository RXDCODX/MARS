namespace MARS.Shikimori.Application.Models;

/// <summary>
/// Персонаж в доменном виде. Аниме приходят работами с типом и датой выхода,
/// манга — строками: выбор названия остаётся на стороне
/// <see cref="ShikimoriService"/>, где это правило и записано.
/// </summary>
public record CharacterDetails(
    long Id,
    string Name,
    string? Russian,
    string? Description,
    string? ImagePath,
    IReadOnlyList<ShikimoriAnimeWork> Animes,
    IReadOnlyList<string?> MangaTitles
);
