namespace MARS.Shikimori.Application.Models;

/// <summary>
/// Произведение персонажа с признаками, по которым
/// <see cref="Services.ShikimoriService"/> выбирает основное название:
/// тип работы и дата выхода.
/// </summary>
public sealed record ShikimoriAnimeWork(string? Title, string? Kind, DateTimeOffset? AiredOn);
