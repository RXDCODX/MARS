using MARS.Shared.Constants.Tekken;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Domain.Entities;
using MARS.Tekken.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Tekken.Infrastructure.Postgres.Repositories;

public sealed class TekkenRepository(IDbContextFactory<TekkenDbContext> factory) : ITekkenRepository
{
    public async Task<TrackerSettings> GetSettingsAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db
                .Settings.AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.Id == TrackerSettingsConstants.SingletonId,
                    cancellationToken
                )
            ?? new TrackerSettings();
    }

    public async Task SaveSettingsAsync(
        TrackerSettings settings,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.Settings.FindAsync(
            [TrackerSettingsConstants.SingletonId],
            cancellationToken
        );

        if (existing is null)
        {
            settings.Id = TrackerSettingsConstants.SingletonId;
            db.Settings.Add(settings);
        }
        else
        {
            existing.PollIntervalSeconds = settings.PollIntervalSeconds;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<TrackedTarget?> GetTargetAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db
            .Targets.AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Id == TrackedTargetConstants.SingletonId,
                cancellationToken
            );
    }

    public async Task SaveTargetAsync(
        TrackedTarget target,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await UpsertTargetAsync(db, target, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<TekkenConnectionState?> GetConnectionAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db
            .Connections.AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Id == TekkenConnectionStateConstants.SingletonId,
                cancellationToken
            );
    }

    public async Task SaveConnectionAsync(
        TekkenConnectionState connection,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.Connections.FindAsync(
            [TekkenConnectionStateConstants.SingletonId],
            cancellationToken
        );

        if (existing is null)
        {
            connection.Id = TekkenConnectionStateConstants.SingletonId;
            db.Connections.Add(connection);
        }
        else
        {
            existing.BackendUserId = connection.BackendUserId;
            existing.ProtectedSession = connection.ProtectedSession;
            existing.LastAuthorizedAtUtc = connection.LastAuthorizedAtUtc;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlySet<string>> GetKnownBattleIdsAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var ids = await db
            .RankedBattles.AsNoTracking()
            .Where(item => item.PolarisId == polarisId)
            .Select(item => item.BattleId)
            .ToListAsync(cancellationToken);

        return ids.ToHashSet(StringComparer.Ordinal);
    }

    public async Task SavePollResultAsync(
        TrackedTarget target,
        IReadOnlyCollection<RankedBattle> newBattles,
        RankPointChange? pointChange,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await UpsertTargetAsync(db, target, cancellationToken);

        if (newBattles.Count > 0)
        {
            db.RankedBattles.AddRange(newBattles);
        }

        if (pointChange is not null)
        {
            db.RankPointChanges.Add(pointChange);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ClearTargetAndDataAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.RankedBattles.ExecuteDeleteAsync(cancellationToken);
        await db.RankPointChanges.ExecuteDeleteAsync(cancellationToken);
        await db.Targets.ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RankedBattle>> GetBattlesSinceAsync(
        string polarisId,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db
            .RankedBattles.AsNoTracking()
            .Where(item => item.PolarisId == polarisId && item.BattleAtUtc >= sinceUtc)
            .OrderBy(item => item.BattleAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RankPointChange>> GetPointChangesSinceAsync(
        string polarisId,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db
            .RankPointChanges.AsNoTracking()
            .Where(item => item.PolarisId == polarisId && item.ObservedAtUtc >= sinceUtc)
            .OrderBy(item => item.ObservedAtUtc)
            .ToListAsync(cancellationToken);
    }

    private static async Task UpsertTargetAsync(
        TekkenDbContext db,
        TrackedTarget target,
        CancellationToken cancellationToken
    )
    {
        target.Id = TrackedTargetConstants.SingletonId;
        var existing = await db.Targets.FindAsync(
            [TrackedTargetConstants.SingletonId],
            cancellationToken
        );

        if (existing is null)
        {
            db.Targets.Add(target);
        }
        else
        {
            db.Entry(existing).CurrentValues.SetValues(target);
        }
    }
}
