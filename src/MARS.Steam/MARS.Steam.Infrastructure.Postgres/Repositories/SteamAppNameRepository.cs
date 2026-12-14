using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Steam.Infrastructure.Postgres.Repositories;

/// <summary>Кэш справочника игр: имя игры не меняется, поэтому строка живёт долго.</summary>
public sealed class SteamAppNameRepository(IDbContextFactory<SteamDbContext> contextFactory)
    : ISteamAppNameRepository
{
    public async Task<SteamAppName?> GetAsync(
        int appId,
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context
            .AppNames.AsNoTracking()
            .FirstOrDefaultAsync(appName => appName.AppId == appId, cancellationToken);
    }

    public async Task SaveAsync(SteamAppName appName, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await context.AppNames.FirstOrDefaultAsync(
            entity => entity.AppId == appName.AppId,
            cancellationToken
        );

        if (existing is null)
        {
            await context.AppNames.AddAsync(appName, cancellationToken);
        }
        else
        {
            existing.Name = appName.Name;
            existing.ResolvedAtUtc = appName.ResolvedAtUtc;
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
