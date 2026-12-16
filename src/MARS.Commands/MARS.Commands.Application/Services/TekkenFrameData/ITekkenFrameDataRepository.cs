using MARS.Commands.Domain.Entities;

namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Хранилище синхронизированной фреймдаты Tekken 8 в PostgreSQL.
/// </summary>
public interface ITekkenFrameDataRepository
{
    Task<IReadOnlyList<TekkenCharacter>> GetRosterAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<TekkenMove>> GetMovesAsync(
        string characterSlug,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Заменяет состав персонажей данными sitemap. Персонажи, пропавшие из
    /// источника, удаляются вместе с мувами; у оставшихся сохраняется
    /// <see cref="TekkenCharacter.LastSyncedAtUtc"/>.
    /// </summary>
    Task ReplaceRosterAsync(
        IReadOnlyList<TekkenCharacter> characters,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Заменяет мувлист персонажа и отмечает время успешной синхронизации.
    /// </summary>
    Task ReplaceMovesAsync(
        string characterSlug,
        IReadOnlyList<TekkenMove> moves,
        DateTimeOffset syncedAtUtc,
        CancellationToken cancellationToken
    );
}
