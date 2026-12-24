using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.YouTube.Infrastructure.Postgres.Repositories;

/// <summary>
/// PostgreSQL-хранилище наблюдаемого состояния userscript: атомарные upsert-ы
/// обновляют только свои колонки и не затирают heartbeat/client-log/sync.
/// </summary>
public sealed class PostgresCookieUserscriptStateStore(
    IDbContextFactory<YouTubeCookiesDbContext> factory,
    YouTubeCookiesMigrationRunner migrationRunner
) : ICookieUserscriptStateStore
{
    public async Task<IReadOnlyList<CookieUserscriptState>> GetAllAsync(
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await context.UserscriptStates.AsNoTracking().ToListAsync(cancellationToken);

        return rows.Select(Map).ToList();
    }

    public async Task RecordHeartbeatAsync(
        CookieProvider provider,
        DateTimeOffset seenAtUtc,
        string kind,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var seenAt = seenAtUtc.UtcDateTime;
        var kindValue = Truncate(kind, 64);
        var version = Truncate(loaderVersion, 64);

        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO youtube.cookie_userscript_state
                (provider, last_seen_at_utc, last_seen_kind, loader_version, script_revision)
            VALUES
                ({slug}, {seenAt}, {kindValue}, {version}, {scriptRevision})
            ON CONFLICT (provider) DO UPDATE SET
                last_seen_at_utc = EXCLUDED.last_seen_at_utc,
                last_seen_kind = EXCLUDED.last_seen_kind,
                loader_version = COALESCE(EXCLUDED.loader_version, youtube.cookie_userscript_state.loader_version),
                script_revision = COALESCE(EXCLUDED.script_revision, youtube.cookie_userscript_state.script_revision)
            WHERE youtube.cookie_userscript_state.last_seen_at_utc IS NULL
                OR youtube.cookie_userscript_state.last_seen_at_utc <= EXCLUDED.last_seen_at_utc
            """,
            cancellationToken
        );
    }

    public async Task RecordClientLogAsync(
        CookieProvider provider,
        DateTimeOffset occurredAtUtc,
        string level,
        string action,
        string message,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var occurredAt = occurredAtUtc.UtcDateTime;
        var levelValue = Truncate(level, 16);
        var actionValue = Truncate(action, 64);
        var version = Truncate(loaderVersion, 64);

        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO youtube.cookie_userscript_state
                (provider, last_seen_at_utc, last_seen_kind, loader_version, script_revision,
                 last_client_log_at_utc, last_client_log_level, last_client_log_action, last_client_log_message)
            VALUES
                ({slug}, {occurredAt}, {actionValue}, {version}, {scriptRevision},
                 {occurredAt}, {levelValue}, {actionValue}, {message})
            ON CONFLICT (provider) DO UPDATE SET
                last_seen_at_utc = EXCLUDED.last_seen_at_utc,
                last_seen_kind = EXCLUDED.last_seen_kind,
                loader_version = COALESCE(EXCLUDED.loader_version, youtube.cookie_userscript_state.loader_version),
                script_revision = COALESCE(EXCLUDED.script_revision, youtube.cookie_userscript_state.script_revision),
                last_client_log_at_utc = EXCLUDED.last_client_log_at_utc,
                last_client_log_level = EXCLUDED.last_client_log_level,
                last_client_log_action = EXCLUDED.last_client_log_action,
                last_client_log_message = EXCLUDED.last_client_log_message
            WHERE youtube.cookie_userscript_state.last_seen_at_utc IS NULL
                OR youtube.cookie_userscript_state.last_seen_at_utc <= EXCLUDED.last_seen_at_utc
            """,
            cancellationToken
        );
    }

    public Task RecordVersionAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        CancellationToken cancellationToken
    ) =>
        RecordVersionCoreAsync(
            provider,
            loaderVersion,
            scriptRevision,
            DateTimeOffset.UtcNow,
            advanceLastSeen: false,
            cancellationToken
        );

    public Task RecordVersionAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        DateTimeOffset observedAtUtc,
        CancellationToken cancellationToken
    ) =>
        RecordVersionCoreAsync(
            provider,
            loaderVersion,
            scriptRevision,
            observedAtUtc,
            advanceLastSeen: true,
            cancellationToken
        );

    public async Task RecordSyncAsync(
        CookieSyncAttempt attempt,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(attempt.Provider);
        var occurredAt = attempt.OccurredAtUtc.UtcDateTime;
        var outcome = Truncate(attempt.Outcome, 64);
        var domains = attempt.Domains.Count == 0 ? null : string.Join('\n', attempt.Domains);

        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO youtube.cookie_userscript_state
                (provider, last_sync_at_utc, last_sync_outcome, last_sync_message,
                 last_sync_cookie_count, last_sync_domains, last_sync_revision,
                 last_sync_compared_jar_revision, last_sync_matches_jar)
            VALUES
                ({slug}, {occurredAt}, {outcome}, {attempt.Message},
                 {attempt.CookieCount}, {domains}, {attempt.Revision},
                 {attempt.ComparedJarRevision}, {attempt.MatchesStoredJar})
            ON CONFLICT (provider) DO UPDATE SET
                last_sync_at_utc = EXCLUDED.last_sync_at_utc,
                last_sync_outcome = EXCLUDED.last_sync_outcome,
                last_sync_message = EXCLUDED.last_sync_message,
                last_sync_cookie_count = EXCLUDED.last_sync_cookie_count,
                last_sync_domains = EXCLUDED.last_sync_domains,
                last_sync_revision = EXCLUDED.last_sync_revision,
                last_sync_compared_jar_revision = EXCLUDED.last_sync_compared_jar_revision,
                last_sync_matches_jar = EXCLUDED.last_sync_matches_jar
            WHERE youtube.cookie_userscript_state.last_sync_at_utc IS NULL
                OR youtube.cookie_userscript_state.last_sync_at_utc <= EXCLUDED.last_sync_at_utc
            """,
            cancellationToken
        );
    }

    public async Task RecordUserscriptHeartbeatAsync(
        CookieProvider provider,
        DateTimeOffset seenAtUtc,
        string kind,
        string? loaderVersion,
        int? scriptRevision,
        IReadOnlyList<string>? capabilities,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var seenAt = seenAtUtc.UtcDateTime;
        var kindValue = Truncate(kind, 64);
        var version = Truncate(loaderVersion, 64);
        var capabilitiesValue = capabilities is null ? null : NormalizeCapabilities(capabilities);
        var capabilitiesUpdatedAt = capabilities is null ? (DateTime?)null : seenAt;

        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO youtube.cookie_userscript_state
                (provider, last_seen_at_utc, last_seen_kind, loader_version, script_revision,
                 capabilities, capabilities_updated_at_utc)
            VALUES
                ({slug}, {seenAt}, {kindValue}, {version}, {scriptRevision},
                 {capabilitiesValue}, {capabilitiesUpdatedAt})
            ON CONFLICT (provider) DO UPDATE SET
                last_seen_at_utc = EXCLUDED.last_seen_at_utc,
                last_seen_kind = EXCLUDED.last_seen_kind,
                loader_version = COALESCE(EXCLUDED.loader_version, youtube.cookie_userscript_state.loader_version),
                script_revision = COALESCE(EXCLUDED.script_revision, youtube.cookie_userscript_state.script_revision),
                capabilities = COALESCE(EXCLUDED.capabilities, youtube.cookie_userscript_state.capabilities),
                capabilities_updated_at_utc = COALESCE(EXCLUDED.capabilities_updated_at_utc, youtube.cookie_userscript_state.capabilities_updated_at_utc)
            WHERE youtube.cookie_userscript_state.last_seen_at_utc IS NULL
                OR youtube.cookie_userscript_state.last_seen_at_utc <= EXCLUDED.last_seen_at_utc
            """,
            cancellationToken
        );
    }

    public async Task RequestSyncAsync(
        CookieProvider provider,
        DateTimeOffset requestedAtUtc,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var requestedAt = requestedAtUtc.UtcDateTime;

        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO youtube.cookie_userscript_state
                (provider, sync_requested_at_utc)
            VALUES
                ({slug}, {requestedAt})
            ON CONFLICT (provider) DO UPDATE SET
                sync_requested_at_utc = GREATEST(
                    youtube.cookie_userscript_state.sync_requested_at_utc,
                    EXCLUDED.sync_requested_at_utc
                )
            """,
            cancellationToken
        );
    }

    public async Task RequestPingAsync(
        CookieProvider provider,
        DateTimeOffset requestedAtUtc,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var requestedAt = requestedAtUtc.UtcDateTime;

        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO youtube.cookie_userscript_state
                (provider, ping_requested_at_utc)
            VALUES
                ({slug}, {requestedAt})
            ON CONFLICT (provider) DO UPDATE SET
                ping_requested_at_utc = GREATEST(
                    youtube.cookie_userscript_state.ping_requested_at_utc,
                    EXCLUDED.ping_requested_at_utc
                )
            """,
            cancellationToken
        );
    }

    private async Task RecordVersionCoreAsync(
        CookieProvider provider,
        string? loaderVersion,
        int? scriptRevision,
        DateTimeOffset observedAtUtc,
        bool advanceLastSeen,
        CancellationToken cancellationToken
    )
    {
        await migrationRunner.EnsureReadyAsync(cancellationToken);
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var slug = CookieProviderIds.ToSlug(provider);
        var version = Truncate(loaderVersion, 64);
        var observedAt = observedAtUtc.UtcDateTime;

        if (advanceLastSeen)
        {
            await context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO youtube.cookie_userscript_state
                    (provider, last_seen_at_utc, last_seen_kind, loader_version, script_revision)
                VALUES
                    ({slug}, {observedAt}, 'sync', {version}, {scriptRevision})
                ON CONFLICT (provider) DO UPDATE SET
                    last_seen_at_utc = EXCLUDED.last_seen_at_utc,
                    last_seen_kind = COALESCE(youtube.cookie_userscript_state.last_seen_kind, EXCLUDED.last_seen_kind),
                    loader_version = COALESCE(EXCLUDED.loader_version, youtube.cookie_userscript_state.loader_version),
                    script_revision = COALESCE(EXCLUDED.script_revision, youtube.cookie_userscript_state.script_revision)
                WHERE youtube.cookie_userscript_state.last_seen_at_utc IS NULL
                    OR youtube.cookie_userscript_state.last_seen_at_utc <= EXCLUDED.last_seen_at_utc
                """,
                cancellationToken
            );
            return;
        }

        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO youtube.cookie_userscript_state
                (provider, loader_version, script_revision)
            VALUES
                ({slug}, {version}, {scriptRevision})
            ON CONFLICT (provider) DO UPDATE SET
                loader_version = COALESCE(EXCLUDED.loader_version, youtube.cookie_userscript_state.loader_version),
                script_revision = COALESCE(EXCLUDED.script_revision, youtube.cookie_userscript_state.script_revision)
            WHERE youtube.cookie_userscript_state.last_seen_at_utc IS NULL
                OR youtube.cookie_userscript_state.last_seen_at_utc <= {observedAt}
            """,
            cancellationToken
        );
    }

    private static CookieUserscriptState Map(CookieUserscriptStateEntity entity)
    {
        if (!CookieProviderIds.TryParse(entity.Provider, out var provider))
        {
            throw new InvalidOperationException($"Unknown cookie provider '{entity.Provider}'.");
        }

        var domains = string.IsNullOrWhiteSpace(entity.LastSyncDomains)
            ? []
            : entity
                .LastSyncDomains.Split(
                    '\n',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
                .ToList();
        IReadOnlyList<string>? capabilities = null;

        if (entity.CapabilitiesUpdatedAtUtc is not null)
        {
            capabilities = string.IsNullOrWhiteSpace(entity.Capabilities)
                ? []
                : entity
                    .Capabilities.Split(
                        '\n',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                    .ToList();
        }

        return new CookieUserscriptState(
            provider,
            ToUtcOffset(entity.LastSeenAtUtc),
            entity.LastSeenKind,
            entity.LoaderVersion,
            entity.ScriptRevision,
            ToUtcOffset(entity.LastClientLogAtUtc),
            entity.LastClientLogLevel,
            entity.LastClientLogAction,
            entity.LastClientLogMessage,
            ToUtcOffset(entity.LastSyncAtUtc),
            entity.LastSyncOutcome,
            entity.LastSyncMessage,
            entity.LastSyncCookieCount,
            domains,
            entity.LastSyncRevision,
            entity.LastSyncComparedJarRevision,
            entity.LastSyncMatchesJar,
            capabilities,
            ToUtcOffset(entity.CapabilitiesUpdatedAtUtc),
            ToUtcOffset(entity.SyncRequestedAtUtc),
            ToUtcOffset(entity.PingRequestedAtUtc)
        );
    }

    private static string NormalizeCapabilities(IReadOnlyList<string> capabilities) =>
        string.Join(
            '\n',
            UserscriptCapabilityConstants.All.Where(key =>
                capabilities.Contains(key, StringComparer.Ordinal)
            )
        );

    private static DateTimeOffset? ToUtcOffset(DateTime? value) =>
        value is null
            ? null
            : new DateTimeOffset(DateTime.SpecifyKind(value.Value, DateTimeKind.Utc));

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
