using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Infrastructure.Postgres.Repositories;

/// <summary>
/// PostgreSQL-хранилище журнала событий cookies с retention 30 дней и 5000 записей.
/// </summary>
public sealed class PostgresCookieEventStore(
    IDbContextFactory<YouTubeCookiesDbContext> factory,
    YouTubeCookiesMigrationRunner migrationRunner,
    ILogger<PostgresCookieEventStore> logger
) : ICookieEventStore
{
    private const int MaxRetainedEvents = 5000;
    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    public async Task AddAsync(CookieEventEntry entry, CancellationToken cancellationToken)
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        context.CookieEvents.Add(
            new CookieEventEntity
            {
                OccurredAtUtc = entry.OccurredAtUtc.UtcDateTime,
                Provider = entry.Provider,
                Source = entry.Source,
                Action = entry.Action,
                Outcome = entry.Outcome,
                Level = entry.Level,
                Message = entry.Message,
                DurationMs = entry.DurationMs,
                Revision = entry.Revision,
            }
        );
        await context.SaveChangesAsync(cancellationToken);

        try
        {
            await PruneAsync(context, entry.OccurredAtUtc, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось удалить старые записи журнала cookies.");
        }
    }

    public async Task<IReadOnlyList<StoredCookieEvent>> QueryAsync(
        string? provider,
        string? source,
        int limit,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var query = context.CookieEvents.AsNoTracking().AsQueryable();

        if (provider is not null)
        {
            query = query.Where(item => item.Provider == provider);
        }

        if (source is not null)
        {
            query = query.Where(item => item.Source == source);
        }

        var rows = await query
            .OrderByDescending(item => item.OccurredAtUtc)
            .ThenByDescending(item => item.Id)
            .Take(Math.Max(1, limit))
            .ToListAsync(cancellationToken);

        return rows.Select(Map).ToList();
    }

    private static async Task PruneAsync(
        YouTubeCookiesDbContext context,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var cutoff = (now - Retention).UtcDateTime;
        await context
            .CookieEvents.Where(item => item.OccurredAtUtc < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        var overflow = await context
            .CookieEvents.OrderByDescending(item => item.Id)
            .Skip(MaxRetainedEvents)
            .Take(1)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);

        if (overflow.Count > 0)
        {
            var thresholdId = overflow[0];
            await context
                .CookieEvents.Where(item => item.Id <= thresholdId)
                .ExecuteDeleteAsync(cancellationToken);
        }
    }

    private static StoredCookieEvent Map(CookieEventEntity entity) =>
        new(
            entity.Id,
            new DateTimeOffset(DateTime.SpecifyKind(entity.OccurredAtUtc, DateTimeKind.Utc)),
            entity.Provider,
            entity.Source,
            entity.Action,
            entity.Outcome,
            entity.Level,
            entity.Message,
            entity.DurationMs,
            entity.Revision
        );
}
