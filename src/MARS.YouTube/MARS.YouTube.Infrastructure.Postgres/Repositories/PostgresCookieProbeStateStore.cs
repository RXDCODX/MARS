using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.YouTube.Infrastructure.Postgres.Repositories;

/// <summary>
/// PostgreSQL-хранилище последнего результата живой проверки cookies:
/// более старая по времени проба не перезаписывает более новую.
/// </summary>
public sealed class PostgresCookieProbeStateStore(
    IDbContextFactory<YouTubeCookiesDbContext> factory,
    YouTubeCookiesMigrationRunner migrationRunner
) : ICookieProbeStateStore
{
    public async Task<IReadOnlyList<CookieProbeState>> GetAllAsync(
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await context.ProbeStates.AsNoTracking().ToListAsync(cancellationToken);

        return rows.Select(Map).ToList();
    }

    public async Task RecordAsync(CookieProbeState state, CancellationToken cancellationToken)
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(state.Provider);
        var probedAt = state.ProbedAtUtc.UtcDateTime;
        var source = Truncate(state.Source, 32) ?? string.Empty;
        var scope = Truncate(state.Scope, 16) ?? string.Empty;
        var outcome = Truncate(state.Outcome, 32) ?? string.Empty;
        var stage = state.Stage switch
        {
            CookieProbeStage.Precheck => "precheck",
            CookieProbeStage.Reference => "reference",
            CookieProbeStage.Canary => "canary",
            _ => null,
        };
        var failedTarget = Truncate(state.FailedTarget, 1024);

        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO youtube.cookie_probe_state
                (provider, probed_at_utc, source, scope, outcome, stage, failed_target, message)
            VALUES
                ({slug}, {probedAt}, {source}, {scope}, {outcome}, {stage}, {failedTarget}, {state.Message})
            ON CONFLICT (provider) DO UPDATE SET
                probed_at_utc = EXCLUDED.probed_at_utc,
                source = EXCLUDED.source,
                scope = EXCLUDED.scope,
                outcome = EXCLUDED.outcome,
                stage = EXCLUDED.stage,
                failed_target = EXCLUDED.failed_target,
                message = EXCLUDED.message
            WHERE youtube.cookie_probe_state.probed_at_utc <= EXCLUDED.probed_at_utc
            """,
            cancellationToken
        );
    }

    private static CookieProbeState Map(CookieProbeStateEntity entity)
    {
        if (!CookieProviderIds.TryParse(entity.Provider, out var provider))
        {
            throw new InvalidOperationException($"Unknown cookie provider '{entity.Provider}'.");
        }

        return new CookieProbeState(
            provider,
            new DateTimeOffset(DateTime.SpecifyKind(entity.ProbedAtUtc, DateTimeKind.Utc)),
            entity.Source,
            entity.Scope,
            entity.Outcome,
            ParseStage(entity.Stage),
            entity.FailedTarget,
            entity.Message
        );
    }

    private static CookieProbeStage? ParseStage(string? value) =>
        value switch
        {
            "precheck" => CookieProbeStage.Precheck,
            "reference" => CookieProbeStage.Reference,
            "canary" => CookieProbeStage.Canary,
            _ => null,
        };

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();

        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
