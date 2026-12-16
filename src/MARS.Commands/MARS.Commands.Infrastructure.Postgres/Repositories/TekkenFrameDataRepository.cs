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
}
