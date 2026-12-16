using System.Diagnostics.CodeAnalysis;
using MARS.Commands.Application.Services.TekkenFrameData;
using MARS.Commands.Domain.Entities;
using MARS.Commands.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Commands.Infrastructure.Postgres.Repositories;

[ExcludeFromCodeCoverage]
public sealed class TekkenFrameDataRepository(CommandsDbContext dbContext)
    : ITekkenFrameDataRepository
{
    public async Task<IReadOnlyList<TekkenCharacter>> GetRosterAsync(
        CancellationToken cancellationToken
    )
    {
        return await dbContext
            .TekkenCharacters.AsNoTracking()
            .OrderBy(character => character.Slug)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TekkenMove>> GetMovesAsync(
        string characterSlug,
        CancellationToken cancellationToken
    )
    {
        return await dbContext
            .TekkenMoves.AsNoTracking()
            .Where(move => move.CharacterSlug == characterSlug)
            .OrderBy(move => move.Command)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> GetMoveCountsAsync(
        CancellationToken cancellationToken
    )
    {
        return await dbContext
            .TekkenMoves.AsNoTracking()
            .GroupBy(move => move.CharacterSlug)
            .Select(group => new { Slug = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Slug, item => item.Count, cancellationToken);
    }

    public async Task<IReadOnlyList<TekkenCharacterAlias>> GetAliasesAsync(
        CancellationToken cancellationToken
    )
    {
        return await dbContext
            .TekkenCharacterAliases.AsNoTracking()
            .OrderBy(alias => alias.CharacterSlug)
            .ThenBy(alias => alias.Alias)
            .ToListAsync(cancellationToken);
    }

    public async Task ReplaceRosterAsync(
        IReadOnlyList<TekkenCharacter> characters,
        CancellationToken cancellationToken
    )
    {
        var existing = await dbContext.TekkenCharacters.ToListAsync(cancellationToken);
        var bySlug = existing.ToDictionary(
            character => character.Slug,
            StringComparer.OrdinalIgnoreCase
        );
        var incomingSlugs = characters
            .Select(character => character.Slug)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var stale in existing.Where(character => !incomingSlugs.Contains(character.Slug)))
        {
            dbContext.TekkenCharacters.Remove(stale);
        }

        foreach (var incoming in characters)
        {
            if (bySlug.TryGetValue(incoming.Slug, out var current))
            {
                current.Name = incoming.Name;
                current.PageUrl = incoming.PageUrl;
                current.ImageUrl = incoming.ImageUrl;
            }
            else
            {
                incoming.LastSyncedAtUtc = default;
                dbContext.TekkenCharacters.Add(incoming);
            }
        }

        await dbContext
            .TekkenCharacterAliases.Where(alias => !incomingSlugs.Contains(alias.CharacterSlug))
            .ExecuteDeleteAsync(cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ReplaceMovesAsync(
        string characterSlug,
        IReadOnlyList<TekkenMove> moves,
        DateTimeOffset syncedAtUtc,
        CancellationToken cancellationToken
    )
    {
        var character = await dbContext.TekkenCharacters.FirstOrDefaultAsync(
            item => item.Slug == characterSlug,
            cancellationToken
        );

        if (character is null)
        {
            throw new InvalidOperationException(
                $"Персонаж '{characterSlug}' не найден в ростере фреймдаты."
            );
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            cancellationToken
        );

        var oldMoves = await dbContext
            .TekkenMoves.Where(move => move.CharacterSlug == characterSlug)
            .ToListAsync(cancellationToken);

        dbContext.TekkenMoves.RemoveRange(oldMoves);
        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var move in moves)
        {
            move.CharacterSlug = characterSlug;
            dbContext.TekkenMoves.Add(move);
        }

        character.LastSyncedAtUtc = syncedAtUtc;
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ReplaceAliasesAsync(
        string characterSlug,
        IReadOnlyList<string> aliases,
        CancellationToken cancellationToken
    )
    {
        var exists = await dbContext.TekkenCharacters.AnyAsync(
            character => character.Slug == characterSlug,
            cancellationToken
        );

        if (!exists)
        {
            throw new ArgumentException(
                $"Персонаж '{characterSlug}' не найден.",
                nameof(characterSlug)
            );
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            cancellationToken
        );
        await dbContext
            .TekkenCharacterAliases.Where(alias => alias.CharacterSlug == characterSlug)
            .ExecuteDeleteAsync(cancellationToken);

        foreach (var alias in aliases.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            dbContext.TekkenCharacterAliases.Add(
                new TekkenCharacterAlias { CharacterSlug = characterSlug, Alias = alias }
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetImageSourceUrlsAsync(
        CancellationToken cancellationToken
    )
    {
        return await dbContext
            .TekkenCharacterImages.AsNoTracking()
            .ToDictionaryAsync(
                image => image.CharacterSlug,
                image => image.SourceUrl,
                cancellationToken
            );
    }

    public async Task<TekkenCharacterImage?> GetImageAsync(
        string characterSlug,
        CancellationToken cancellationToken
    )
    {
        return await dbContext
            .TekkenCharacterImages.AsNoTracking()
            .FirstOrDefaultAsync(image => image.CharacterSlug == characterSlug, cancellationToken);
    }

    public async Task SaveImageAsync(
        TekkenCharacterImage image,
        CancellationToken cancellationToken
    )
    {
        var existing = await dbContext.TekkenCharacterImages.FirstOrDefaultAsync(
            item => item.CharacterSlug == image.CharacterSlug,
            cancellationToken
        );

        if (existing is null)
        {
            dbContext.TekkenCharacterImages.Add(image);
        }
        else
        {
            existing.Bytes = image.Bytes;
            existing.ContentType = image.ContentType;
            existing.SourceUrl = image.SourceUrl;
            existing.ETag = image.ETag;
            existing.UpdatedAtUtc = image.UpdatedAtUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
