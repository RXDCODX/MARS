using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.Postgres;
using MARS.YouTube.Infrastructure.Postgres.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class PostgresCookieStateStoresTests : IDisposable
{
    private readonly YouTubeCookiesTestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task UserscriptStatePartialUpsertsPreserveNeighbouringFields()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateUserscriptStateStore();
        var start = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);

        await store.RecordHeartbeatAsync(
            CookieProvider.YouTube,
            start,
            "heartbeat",
            "1.1.4",
            2,
            ct
        );
        await store.RecordSyncAsync(
            new CookieSyncAttempt(
                CookieProvider.YouTube,
                start.AddMinutes(1),
                "saved",
                "Cookies проверены и сохранены.",
                3,
                ["youtube.com", "google.com"],
                1,
                1,
                true
            ),
            ct
        );
        await store.RecordClientLogAsync(
            CookieProvider.YouTube,
            start.AddMinutes(2),
            "error",
            "runtime-exec-failed",
            "boom",
            "1.1.4",
            3,
            ct
        );

        var afterClientLog = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal(start.AddMinutes(2), afterClientLog.LastSeenAtUtc);
        Assert.Equal("runtime-exec-failed", afterClientLog.LastSeenKind);
        Assert.Equal("1.1.4", afterClientLog.LoaderVersion);
        Assert.Equal(3, afterClientLog.ScriptRevision);
        Assert.Equal(start.AddMinutes(1), afterClientLog.LastSyncAtUtc);
        Assert.Equal("saved", afterClientLog.LastSyncOutcome);
        Assert.Equal(3, afterClientLog.LastSyncCookieCount);
        Assert.Equal(["youtube.com", "google.com"], afterClientLog.LastSyncDomains);
        Assert.Equal(1, afterClientLog.LastSyncRevision);
        Assert.Equal(1, afterClientLog.LastSyncComparedJarRevision);
        Assert.True(afterClientLog.LastSyncMatchesJar);
        Assert.Equal(start.AddMinutes(2), afterClientLog.LastClientLogAtUtc);
        Assert.Equal("error", afterClientLog.LastClientLogLevel);
        Assert.Equal("runtime-exec-failed", afterClientLog.LastClientLogAction);
        Assert.Equal("boom", afterClientLog.LastClientLogMessage);

        await store.RecordVersionAsync(CookieProvider.YouTube, "1.1.5", 4, ct);
        await store.RecordHeartbeatAsync(
            CookieProvider.YouTube,
            start.AddMinutes(-10),
            "heartbeat",
            "0.9.0",
            1,
            ct
        );
        var afterVersion = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal("1.1.5", afterVersion.LoaderVersion);
        Assert.Equal(4, afterVersion.ScriptRevision);
        Assert.Equal(start.AddMinutes(2), afterVersion.LastSeenAtUtc);
        Assert.Equal(start.AddMinutes(1), afterVersion.LastSyncAtUtc);
        Assert.Equal(start.AddMinutes(2), afterVersion.LastClientLogAtUtc);
        Assert.Equal("runtime-exec-failed", afterVersion.LastClientLogAction);

        await store.RecordHeartbeatAsync(
            CookieProvider.YouTube,
            start.AddMinutes(5),
            "heartbeat",
            "1.1.5",
            4,
            ct
        );
        var afterHeartbeat = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal(start.AddMinutes(5), afterHeartbeat.LastSeenAtUtc);
        Assert.Equal("heartbeat", afterHeartbeat.LastSeenKind);
        Assert.Equal(start.AddMinutes(1), afterHeartbeat.LastSyncAtUtc);
        Assert.Equal(start.AddMinutes(2), afterHeartbeat.LastClientLogAtUtc);
    }

    [Fact]
    public async Task ProbeStateIgnoresOlderWritesAndPersistsNewerResult()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateProbeStateStore();
        var start = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);

        await store.RecordAsync(
            new CookieProbeState(
                CookieProvider.YouTube,
                start.AddMinutes(5),
                "userscript",
                "candidate",
                "rejected",
                CookieProbeStage.Canary,
                "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                "Проверка cookies отклонена."
            ),
            ct
        );
        await store.RecordAsync(
            new CookieProbeState(
                CookieProvider.YouTube,
                start,
                "manual",
                "active",
                "verified",
                null,
                null,
                "Cookies проверены через yt-dlp."
            ),
            ct
        );

        var older = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal(start.AddMinutes(5), older.ProbedAtUtc);
        Assert.Equal("userscript", older.Source);
        Assert.Equal("candidate", older.Scope);
        Assert.Equal("rejected", older.Outcome);
        Assert.Equal(CookieProbeStage.Canary, older.Stage);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", older.FailedTarget);
        Assert.Equal("Проверка cookies отклонена.", older.Message);

        await store.RecordAsync(
            new CookieProbeState(
                CookieProvider.YouTube,
                start.AddMinutes(10),
                "scheduled",
                "active",
                "unavailable",
                CookieProbeStage.Reference,
                "https://www.youtube.com/watch?v=i9lYwVm1NDg",
                "Проверка cookies не завершилась за отведённое время."
            ),
            ct
        );

        var newer = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal(start.AddMinutes(10), newer.ProbedAtUtc);
        Assert.Equal("scheduled", newer.Source);
        Assert.Equal("active", newer.Scope);
        Assert.Equal("unavailable", newer.Outcome);
        Assert.Equal(CookieProbeStage.Reference, newer.Stage);
    }

    [Fact]
    public async Task ProbeTargetCheckResultStoresClassifiedOutcomeAndMessage()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateProbeTargetStore();
        var start = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        const string first = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";
        const string second = "https://music.yandex.ru/album/1/track/2";

        await store.RecordFailureAsync(CookieProvider.YouTube, first, start, ct);
        await store.RecordFailureAsync(CookieProvider.YouTube, second, start.AddMinutes(1), ct);
        await store.RecordCheckResultAsync(
            CookieProvider.YouTube,
            first,
            start.AddMinutes(5),
            CookieProbeOutcome.Rejected,
            "Проверка отклонена\u0001\nстрокой",
            ct
        );

        var targets = await store.GetAllAsync(CookieProvider.YouTube, ct);
        Assert.Equal(2, targets.Count);
        var rejected = targets.Single(item => item.Target == first);
        Assert.Equal(start.AddMinutes(5), rejected.LastCheckedAtUtc);
        Assert.Equal(CookieProbeOutcome.Rejected, rejected.LastCheckedOutcome);
        Assert.Equal("Проверка отклонена  строкой", rejected.LastCheckedMessage);

        await store.RecordCheckResultAsync(
            CookieProvider.YouTube,
            first,
            start.AddMinutes(6),
            CookieProbeOutcome.Verified,
            null,
            ct
        );
        var verified = (await store.GetAllAsync(CookieProvider.YouTube, ct)).Single(item =>
            item.Target == first
        );
        Assert.Equal(start.AddMinutes(6), verified.LastCheckedAtUtc);
        Assert.Equal(CookieProbeOutcome.Verified, verified.LastCheckedOutcome);
        Assert.Null(verified.LastCheckedMessage);
    }

    [Fact]
    public async Task UserscriptStateRejectsOlderSignalsAndKeepsIndependentFields()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateUserscriptStateStore();
        var start = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);

        await store.RecordHeartbeatAsync(
            CookieProvider.YouTube,
            start.AddMinutes(10),
            "heartbeat",
            "1.1.4",
            4,
            ct
        );
        await store.RecordHeartbeatAsync(
            CookieProvider.YouTube,
            start.AddMinutes(5),
            "heartbeat",
            "1.1.0",
            1,
            ct
        );
        await store.RecordClientLogAsync(
            CookieProvider.YouTube,
            start.AddMinutes(6),
            "error",
            "old-tab-error",
            "old boom",
            "1.1.0",
            1,
            ct
        );
        await store.RecordVersionAsync(CookieProvider.YouTube, "1.1.0", 1, start.AddMinutes(7), ct);

        var afterOldSignals = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal(start.AddMinutes(10), afterOldSignals.LastSeenAtUtc);
        Assert.Equal("heartbeat", afterOldSignals.LastSeenKind);
        Assert.Equal("1.1.4", afterOldSignals.LoaderVersion);
        Assert.Equal(4, afterOldSignals.ScriptRevision);
        Assert.Null(afterOldSignals.LastClientLogAtUtc);

        await store.RecordSyncAsync(
            new CookieSyncAttempt(
                CookieProvider.YouTube,
                start.AddMinutes(20),
                "saved",
                "new sync",
                2,
                ["youtube.com"],
                1,
                1,
                true
            ),
            ct
        );
        await store.RecordSyncAsync(
            new CookieSyncAttempt(
                CookieProvider.YouTube,
                start.AddMinutes(15),
                "rejected",
                "old sync",
                1,
                ["google.com"],
                null,
                1,
                false
            ),
            ct
        );

        var afterOldSync = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal(start.AddMinutes(20), afterOldSync.LastSyncAtUtc);
        Assert.Equal("saved", afterOldSync.LastSyncOutcome);
        Assert.True(afterOldSync.LastSyncMatchesJar);
        Assert.Equal(start.AddMinutes(10), afterOldSync.LastSeenAtUtc);

        await store.RecordVersionAsync(
            CookieProvider.YouTube,
            "1.1.5",
            5,
            start.AddMinutes(25),
            ct
        );
        await store.RecordVersionAsync(
            CookieProvider.YouTube,
            "1.1.6",
            6,
            start.AddMinutes(25),
            ct
        );
        var afterVersion = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal("1.1.6", afterVersion.LoaderVersion);
        Assert.Equal(6, afterVersion.ScriptRevision);
        Assert.Equal(start.AddMinutes(25), afterVersion.LastSeenAtUtc);
        Assert.Equal("heartbeat", afterVersion.LastSeenKind);
        Assert.Equal(start.AddMinutes(20), afterVersion.LastSyncAtUtc);
        Assert.Null(afterVersion.LastClientLogAtUtc);

        await store.RecordSyncAsync(
            new CookieSyncAttempt(
                CookieProvider.YouTube,
                start.AddMinutes(20),
                "verified",
                "equal timestamp sync",
                3,
                ["youtube.com"],
                2,
                2,
                true
            ),
            ct
        );
        var afterEqualSync = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal("verified", afterEqualSync.LastSyncOutcome);
        Assert.Equal(3, afterEqualSync.LastSyncCookieCount);

        await store.RecordHeartbeatAsync(
            CookieProvider.YouTube,
            start.AddMinutes(25),
            "heartbeat-equal",
            "1.1.7",
            7,
            ct
        );
        var afterEqualHeartbeat = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal("heartbeat-equal", afterEqualHeartbeat.LastSeenKind);
        Assert.Equal("1.1.7", afterEqualHeartbeat.LoaderVersion);
        Assert.Equal(7, afterEqualHeartbeat.ScriptRevision);
        Assert.Equal(start.AddMinutes(20), afterEqualHeartbeat.LastSyncAtUtc);
    }

    [Fact]
    public async Task UserscriptHeartbeatCapabilitiesAndRequestsPersistAcrossPartialUpserts()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateUserscriptStateStore();
        var start = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);

        await store.RecordUserscriptHeartbeatAsync(
            CookieProvider.YouTube,
            start,
            "heartbeat",
            "1.1.4",
            3,
            ["gm-cookie", "unknown", "gm-set-value", "gm-cookie"],
            ct
        );

        var row = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal(start, row.LastSeenAtUtc);
        Assert.Equal("heartbeat", row.LastSeenKind);
        Assert.Equal("1.1.4", row.LoaderVersion);
        Assert.Equal(3, row.ScriptRevision);
        Assert.Equal(
            [UserscriptCapabilityConstants.GmCookie, UserscriptCapabilityConstants.GmSetValue],
            row.Capabilities
        );
        Assert.Equal(start, row.CapabilitiesUpdatedAtUtc);
        Assert.False(row.SyncRequestPending);
        Assert.False(row.PingRequestPending);

        var syncRequestedAt = start.AddMinutes(1);
        var pingRequestedAt = start.AddMinutes(2);
        await store.RequestSyncAsync(CookieProvider.YouTube, syncRequestedAt, ct);
        await store.RequestSyncAsync(CookieProvider.YouTube, start, ct);
        await store.RequestPingAsync(CookieProvider.YouTube, pingRequestedAt, ct);
        await store.RequestPingAsync(CookieProvider.YouTube, start, ct);
        var afterRequests = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal(syncRequestedAt, afterRequests.SyncRequestedAtUtc);
        Assert.Equal(pingRequestedAt, afterRequests.PingRequestedAtUtc);
        Assert.Equal("1.1.4", afterRequests.LoaderVersion);
        Assert.Equal(3, afterRequests.ScriptRevision);
        Assert.Equal(
            [UserscriptCapabilityConstants.GmCookie, UserscriptCapabilityConstants.GmSetValue],
            afterRequests.Capabilities
        );
        Assert.Equal(start, afterRequests.CapabilitiesUpdatedAtUtc);
        Assert.True(afterRequests.SyncRequestPending);
        Assert.True(afterRequests.PingRequestPending);

        await store.RecordSyncAsync(
            new CookieSyncAttempt(
                CookieProvider.YouTube,
                start.AddMinutes(3),
                "saved",
                "ok",
                1,
                ["youtube.com"],
                1,
                1,
                true
            ),
            ct
        );
        await store.RecordUserscriptHeartbeatAsync(
            CookieProvider.YouTube,
            start.AddMinutes(3),
            "heartbeat",
            "1.1.4",
            4,
            null,
            ct
        );
        var afterSignals = Assert.Single(await store.GetAllAsync(ct));
        Assert.Equal(start.AddMinutes(3), afterSignals.LastSyncAtUtc);
        Assert.Equal(start.AddMinutes(3), afterSignals.LastSeenAtUtc);
        Assert.Equal(4, afterSignals.ScriptRevision);
        Assert.False(afterSignals.SyncRequestPending);
        Assert.False(afterSignals.PingRequestPending);
        Assert.Equal(
            [UserscriptCapabilityConstants.GmCookie, UserscriptCapabilityConstants.GmSetValue],
            afterSignals.Capabilities
        );
        Assert.Equal(start, afterSignals.CapabilitiesUpdatedAtUtc);

        await using var context = await _factory.CreateDbContextAsync(ct);
        Assert.Contains(
            "20261224103137_AddUserscriptCommandChannel",
            await context.Database.GetAppliedMigrationsAsync(ct)
        );
    }

    [Fact]
    public async Task ProbeTargetCheckResultIgnoresOlderCheck()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateProbeTargetStore();
        var start = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        const string target = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";

        await store.RecordFailureAsync(CookieProvider.YouTube, target, start, ct);
        await store.RecordCheckResultAsync(
            CookieProvider.YouTube,
            target,
            start.AddMinutes(10),
            CookieProbeOutcome.Rejected,
            "fresh rejection",
            ct
        );
        await store.RecordCheckResultAsync(
            CookieProvider.YouTube,
            target,
            start.AddMinutes(5),
            CookieProbeOutcome.Verified,
            null,
            ct
        );

        var afterOlder = (await store.GetAllAsync(CookieProvider.YouTube, ct)).Single();
        Assert.Equal(start.AddMinutes(10), afterOlder.LastCheckedAtUtc);
        Assert.Equal(CookieProbeOutcome.Rejected, afterOlder.LastCheckedOutcome);
        Assert.Equal("fresh rejection", afterOlder.LastCheckedMessage);

        await store.RecordCheckResultAsync(
            CookieProvider.YouTube,
            target,
            start.AddMinutes(10),
            CookieProbeOutcome.Unavailable,
            "equal timestamp",
            ct
        );
        var afterEqual = (await store.GetAllAsync(CookieProvider.YouTube, ct)).Single();
        Assert.Equal(start.AddMinutes(10), afterEqual.LastCheckedAtUtc);
        Assert.Equal(CookieProbeOutcome.Unavailable, afterEqual.LastCheckedOutcome);
        Assert.Equal("equal timestamp", afterEqual.LastCheckedMessage);
    }

    [Fact]
    public async Task ParallelRecordFailureIncrementsCountAndKeepsMaxTimestamps()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateProbeTargetStore();
        var start = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        const string target = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";

        await Task.WhenAll(
            Enumerable
                .Range(0, 16)
                .Select(index =>
                    store.RecordFailureAsync(
                        CookieProvider.YouTube,
                        target,
                        start.AddMinutes(16 - index),
                        ct
                    )
                )
        );

        var row = Assert.Single(await store.GetAllAsync(CookieProvider.YouTube, ct));
        Assert.Equal(target, row.Target);
        Assert.Equal(16, row.FailureCount);
        Assert.Equal(start.AddMinutes(1), row.FirstFailedAtUtc);
        Assert.Equal(start.AddMinutes(16), row.LastFailedAtUtc);
    }

    [Fact]
    public async Task ParallelRecordFailureKeepsHundredTargetLimit()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateProbeTargetStore();
        var start = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        await using (var context = await _factory.CreateDbContextAsync(ct))
        {
            await context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO youtube.cookie_probe_targets
                    (provider, target, failure_count, first_failed_at_utc, last_failed_at_utc)
                SELECT 'youtube', 'https://youtube.test/target/' || g, 1,
                    {start.UtcDateTime} + (g * interval '1 minute'),
                    {start.UtcDateTime} + (g * interval '1 minute')
                FROM generate_series(1, 100) AS g
                """,
                ct
            );
        }

        var newTargets = Enumerable
            .Range(1, 5)
            .Select(index => $"https://youtube.test/new/{index}")
            .ToList();

        await Task.WhenAll(
            newTargets.Select(target =>
                store.RecordFailureAsync(CookieProvider.YouTube, target, start.AddHours(1), ct)
            )
        );

        var counts = await store.GetCountsAsync(ct);
        Assert.Equal(100, counts[CookieProvider.YouTube]);
        var rows = await store.GetAllAsync(CookieProvider.YouTube, ct);
        Assert.Equal(100, rows.Count);
        Assert.All(newTargets, target => Assert.Contains(rows, item => item.Target == target));
    }

    private PostgresCookieUserscriptStateStore CreateUserscriptStateStore() =>
        new(
            _factory,
            new YouTubeCookiesMigrationRunner(
                _factory,
                NullLogger<YouTubeCookiesMigrationRunner>.Instance
            )
        );

    private PostgresCookieProbeStateStore CreateProbeStateStore() =>
        new(
            _factory,
            new YouTubeCookiesMigrationRunner(
                _factory,
                NullLogger<YouTubeCookiesMigrationRunner>.Instance
            )
        );

    private PostgresCookieProbeTargetStore CreateProbeTargetStore() =>
        new(
            _factory,
            new YouTubeCookiesMigrationRunner(
                _factory,
                NullLogger<YouTubeCookiesMigrationRunner>.Instance
            )
        );
}
