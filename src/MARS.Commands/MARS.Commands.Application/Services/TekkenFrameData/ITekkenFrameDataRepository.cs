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

    Task<IReadOnlyDictionary<string, int>> GetMoveCountsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<TekkenCharacterAlias>> GetAliasesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Заменяет состав персонажей данными sitemap. Персонажи, пропавшие из
    /// источника, удаляются вместе с мувами и алиасами; у оставшихся сохраняется
    /// <see cref="TekkenCharacter.LastSyncedAtUtc"/>.
    /// </summary>
    Task ReplaceRosterAsync(
        IReadOnlyList<TekkenCharacter> characters,
        CancellationToken cancellationToken
    );

    Task ReplaceMovesAsync(
        string characterSlug,
        IReadOnlyList<TekkenMove> moves,
        DateTimeOffset syncedAtUtc,
        CancellationToken cancellationToken
    );

    Task ReplaceAliasesAsync(
        string characterSlug,
        IReadOnlyList<string> aliases,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyDictionary<string, string>> GetImageSourceUrlsAsync(
        CancellationToken cancellationToken
    );

    Task<TekkenCharacterImage?> GetImageAsync(
        string characterSlug,
        CancellationToken cancellationToken
    );

    Task SaveImageAsync(TekkenCharacterImage image, CancellationToken cancellationToken);
}
