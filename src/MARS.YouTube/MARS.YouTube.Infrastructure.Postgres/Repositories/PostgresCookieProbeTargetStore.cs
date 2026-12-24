using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MARS.YouTube.Infrastructure.Postgres.Repositories;

/// <summary>
/// PostgreSQL-хранилище canary-целей cookies: до 100 целей на провайдера,
/// upsert по повторному падению и ротация по времени последней проверки.
/// </summary>
public sealed class PostgresCookieProbeTargetStore(
    IDbContextFactory<YouTubeCookiesDbContext> factory,
    YouTubeCookiesMigrationRunner migrationRunner
) : ICookieProbeTargetStore
{
    private const int MaxTargetsPerProvider = 100;
    private const int RecordAttempts = 5;

    public async Task RecordFailureAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset failedAtUtc,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var failedAt = failedAtUtc.UtcDateTime;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await RecordFailureOnceAsync(slug, target, failedAt, cancellationToken);
                return;
            }
            catch (DbUpdateException exception)
                when (attempt < RecordAttempts
                    && exception.InnerException
                        is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
                )
            {
                // Параллельная вставка той же цели: повторяем upsert.
            }
        }
    }

    public async Task<IReadOnlyList<CookieProbeTarget>> GetForProbeAsync(
        CookieProvider provider,
        int limit,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);

        if (limit <= 0)
        {
            return [];
        }

        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var rows = await context
            .ProbeTargets.AsNoTracking()
            .Where(item => item.Provider == slug)
            .OrderBy(item => item.LastCheckedAtUtc == null ? 0 : 1)
            .ThenBy(item => item.LastCheckedAtUtc)
            .ThenBy(item => item.FirstFailedAtUtc)
            .ThenBy(item => item.Target)
            .Take(Math.Min(limit, MaxTargetsPerProvider))
            .ToListAsync(cancellationToken);

        return rows.Select(item => Map(provider, item)).ToList();
    }

    public async Task MarkCheckedAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset checkedAtUtc,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var checkedAt = checkedAtUtc.UtcDateTime;
        await context
            .ProbeTargets.Where(item => item.Provider == slug && item.Target == target)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.LastCheckedAtUtc, checkedAt),
                cancellationToken
            );
    }

    public async Task RecordCheckResultAsync(
        CookieProvider provider,
        string target,
        DateTimeOffset checkedAtUtc,
        CookieProbeOutcome outcome,
        string? message,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var checkedAt = checkedAtUtc.UtcDateTime;
        var outcomeCode = FormatOutcome(outcome);
        var safeMessage = SanitizeMessage(message);
        await context
            .ProbeTargets.Where(item => item.Provider == slug && item.Target == target)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(item => item.LastCheckedAtUtc, checkedAt)
                        .SetProperty(item => item.LastCheckedOutcome, outcomeCode)
                        .SetProperty(item => item.LastCheckedMessage, safeMessage),
                cancellationToken
            );
    }

    public async Task<IReadOnlyList<CookieProbeTarget>> GetAllAsync(
        CookieProvider provider,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var rows = await context
            .ProbeTargets.AsNoTracking()
            .Where(item => item.Provider == slug)
            .OrderByDescending(item => item.LastFailedAtUtc)
            .ThenBy(item => item.Target)
            .Take(MaxTargetsPerProvider)
            .ToListAsync(cancellationToken);

        return rows.Select(item => Map(provider, item)).ToList();
    }

    public async Task RemoveAsync(
        CookieProvider provider,
        string target,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        await context
            .ProbeTargets.Where(item => item.Provider == slug && item.Target == target)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<CookieProvider, int>> GetCountsAsync(
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await context
            .ProbeTargets.AsNoTracking()
            .GroupBy(item => item.Provider)
            .Select(group => new { Provider = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var counts = Enum.GetValues<CookieProvider>().ToDictionary(provider => provider, _ => 0);

        foreach (var row in rows)
        {
            if (CookieProviderIds.TryParse(row.Provider, out var provider))
            {
                counts[provider] = row.Count;
            }
        }

        return counts;
    }

    private async Task RecordFailureOnceAsync(
        string provider,
        string target,
        DateTime failedAtUtc,
        CancellationToken cancellationToken
    )
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(
            cancellationToken
        );
        var entity = await context.ProbeTargets.FirstOrDefaultAsync(
            item => item.Provider == provider && item.Target == target,
            cancellationToken
        );

        if (entity is null)
        {
            entity = new CookieProbeTargetEntity
            {
                Provider = provider,
                Target = target,
                FailureCount = 1,
                FirstFailedAtUtc = failedAtUtc,
                LastFailedAtUtc = failedAtUtc,
            };
            context.ProbeTargets.Add(entity);
        }
        else
        {
            entity.FailureCount += 1;
            entity.LastFailedAtUtc = failedAtUtc;
        }

        await context.SaveChangesAsync(cancellationToken);

        var excess = await context.ProbeTargets.CountAsync(
            item => item.Provider == provider,
            cancellationToken
        );
        excess -= MaxTargetsPerProvider;

        if (excess > 0)
        {
            var evicted = await context
                .ProbeTargets.Where(item => item.Provider == provider && item.Target != target)
                .OrderBy(item => item.LastFailedAtUtc)
                .ThenBy(item => item.FirstFailedAtUtc)
                .ThenBy(item => item.Target)
                .Take(excess)
                .ToListAsync(cancellationToken);
            context.ProbeTargets.RemoveRange(evicted);
            await context.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static CookieProbeTarget Map(CookieProvider provider, CookieProbeTargetEntity entity) =>
        new(
            provider,
            entity.Target,
            entity.FailureCount,
            ToUtcOffset(entity.FirstFailedAtUtc),
            ToUtcOffset(entity.LastFailedAtUtc),
            entity.LastCheckedAtUtc is null ? null : ToUtcOffset(entity.LastCheckedAtUtc.Value),
            ParseOutcome(entity.LastCheckedOutcome),
            entity.LastCheckedMessage
        );

    private static string FormatOutcome(CookieProbeOutcome outcome) =>
        outcome switch
        {
            CookieProbeOutcome.Verified => "verified",
            CookieProbeOutcome.Rejected => "rejected",
            _ => "unavailable",
        };

    private static CookieProbeOutcome? ParseOutcome(string? value) =>
        value switch
        {
            "verified" => CookieProbeOutcome.Verified,
            "rejected" => CookieProbeOutcome.Rejected,
            "unavailable" => CookieProbeOutcome.Unavailable,
            _ => null,
        };

    private static string? SanitizeMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        var sanitized = new string(
            message.Select(character => char.IsControl(character) ? ' ' : character).ToArray()
        ).Trim();

        if (sanitized.Length == 0)
        {
            return null;
        }

        return sanitized.Length <= 1000 ? sanitized : sanitized[..1000];
    }

    private static DateTimeOffset ToUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
