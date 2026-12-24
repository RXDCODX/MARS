using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.Postgres;
using MARS.YouTube.Infrastructure.Postgres.Repositories;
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
            "1.1.3",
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
