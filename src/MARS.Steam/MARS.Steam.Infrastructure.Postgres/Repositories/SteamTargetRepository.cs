using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Steam.Infrastructure.Postgres.Repositories;

/// <summary>
/// Цели вместе с их стримером.
/// </summary>
/// <remarks>
/// Список для фонового цикла читается без отслеживания, а обновление состояния
/// загружает строку заново и копирует поля: обработчик мутирует объект, который
/// пришёл из другого контекста, и прикрепить его напрямую нельзя.
/// </remarks>
public sealed class SteamTargetRepository(
    IDbContextFactory<SteamDbContext> contextFactory,
    TimeProvider timeProvider
) : ISteamTargetRepository
{
    public async Task<IReadOnlyList<SteamTarget>> ListEnabledAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context
            .Targets.AsNoTracking()
            .Include(target => target.Streamer)
            .Where(target => target.IsEnabled && target.Streamer.IsEnabled)
            .OrderBy(target => target.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<SteamTarget?> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context
            .Targets.AsNoTracking()
            .Include(target => target.Streamer)
            .FirstOrDefaultAsync(target => target.Id == id, cancellationToken);
    }

    public async Task<SteamTarget> AddAsync(
        SteamTarget target,
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        target.UpdatedAtUtc = now;

        await context.Targets.AddAsync(target, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return target;
    }

    public async Task<bool> UpdateAsync(
        SteamTarget target,
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await context
            .Targets.Include(entity => entity.Streamer)
            .FirstOrDefaultAsync(entity => entity.Id == target.Id, cancellationToken);

        if (existing is null)
        {
            return false;
        }

        existing.SteamId64 = target.SteamId64;
        existing.DiscordUserId = target.DiscordUserId;
        existing.AppIds = target.AppIds;
        existing.IsEnabled = target.IsEnabled;
        existing.MessageTemplate = target.MessageTemplate;
        existing.SendNonJoinableLobbies = target.SendNonJoinableLobbies;
        existing.LastAppId = target.LastAppId;
        existing.LastLobbyId = target.LastLobbyId;
        existing.LastDestination = target.LastDestination;
        existing.UpdatedAtUtc =
            target.UpdatedAtUtc == default
                ? timeProvider.GetUtcNow().UtcDateTime
                : target.UpdatedAtUtc;

        await context.SaveChangesAsync(cancellationToken);

        target.Streamer = existing.Streamer;
        target.UpdatedAtUtc = existing.UpdatedAtUtc;

        return true;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await context.Targets.FirstOrDefaultAsync(
            entity => entity.Id == id,
            cancellationToken
        );

        if (existing is null)
        {
            return false;
        }

        context.Targets.Remove(existing);
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
