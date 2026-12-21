using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.YouTube.Infrastructure.Postgres.Repositories;

/// <summary>
/// PostgreSQL-хранилище ревизий userscript с прунингом по ревизиям в одной транзакции.
/// </summary>
public sealed class PostgresCookieUserscriptStore(
    IDbContextFactory<YouTubeCookiesDbContext> factory,
    YouTubeCookiesMigrationRunner migrationRunner
) : ICookieUserscriptStore
{
    public async Task<UserscriptRevision?> GetActiveAsync(CancellationToken cancellationToken)
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var entity = await context
            .UserscriptRevisions.AsNoTracking()
            .OrderByDescending(item => item.Revision)
            .FirstOrDefaultAsync(cancellationToken);

        return entity is null ? null : Map(entity);
    }

    public async Task<UserscriptRevision?> FindAsync(
        int revision,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var entity = await context
            .UserscriptRevisions.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Revision == revision, cancellationToken);

        return entity is null ? null : Map(entity);
    }

    public async Task<IReadOnlyList<UserscriptRevision>> ListVisibleAsync(
        int keepUnpinned,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var pinned = await context
            .UserscriptRevisions.AsNoTracking()
            .Where(item => item.IsPinned)
            .ToListAsync(cancellationToken);
        var latestUnpinned = await context
            .UserscriptRevisions.AsNoTracking()
            .Where(item => !item.IsPinned)
            .OrderByDescending(item => item.Revision)
            .Take(Math.Max(0, keepUnpinned))
            .ToListAsync(cancellationToken);

        return pinned
            .Concat(latestUnpinned)
            .DistinctBy(item => item.Revision)
            .OrderByDescending(item => item.Revision)
            .Select(Map)
            .ToList();
    }

    public async Task<UserscriptRevisionCreateResult> CreateAsync(
        string content,
        int sizeBytes,
        DateTimeOffset createdAtUtc,
        bool isPinned,
        int keepUnpinned,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            cancellationToken
        );

        var entity = new UserscriptRevisionEntity
        {
            Content = content,
            SizeBytes = sizeBytes,
            CreatedAtUtc = createdAtUtc.UtcDateTime,
            IsPinned = isPinned,
        };
        context.UserscriptRevisions.Add(entity);
        await context.SaveChangesAsync(cancellationToken);

        var unpinned = await context
            .UserscriptRevisions.Where(item => !item.IsPinned)
            .OrderByDescending(item => item.Revision)
            .ToListAsync(cancellationToken);
        var prunedEntities = unpinned.Skip(Math.Max(0, keepUnpinned)).ToList();
        var pruned = prunedEntities.Select(Map).ToList();

        if (prunedEntities.Count > 0)
        {
            context.UserscriptRevisions.RemoveRange(prunedEntities);
            await context.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return new UserscriptRevisionCreateResult(Map(entity), pruned);
    }

    public async Task<UserscriptRevision?> SetPinnedAsync(
        int revision,
        bool isPinned,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var entity = await context.UserscriptRevisions.FirstOrDefaultAsync(
            item => item.Revision == revision,
            cancellationToken
        );

        if (entity is null)
        {
            return null;
        }

        entity.IsPinned = isPinned;
        await context.SaveChangesAsync(cancellationToken);

        return Map(entity);
    }

    private static UserscriptRevision Map(UserscriptRevisionEntity entity) =>
        new(
            entity.Revision,
            entity.Content,
            entity.IsPinned,
            new DateTimeOffset(DateTime.SpecifyKind(entity.CreatedAtUtc, DateTimeKind.Utc)),
            entity.SizeBytes
        );
}
