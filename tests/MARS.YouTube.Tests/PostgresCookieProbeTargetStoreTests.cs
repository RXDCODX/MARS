using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.Postgres;
using MARS.YouTube.Infrastructure.Postgres.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class PostgresCookieProbeTargetStoreTests : IDisposable
{
    private readonly YouTubeCookiesTestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task RecordUpsertsWithoutDuplicateAndCountsPerProvider()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateStore();
        var first = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        var second = first.AddMinutes(5);
        const string target = "https://www.youtube.com/watch?v=i9lYwVm1NDg";

        await store.RecordFailureAsync(CookieProvider.YouTube, target, first, ct);
        await store.RecordFailureAsync(CookieProvider.YouTube, target, second, ct);
        await store.RecordFailureAsync(
            CookieProvider.YandexMusic,
            "https://music.yandex.ru/album/1/track/2",
            second,
            ct
        );

        var targets = await store.GetForProbeAsync(CookieProvider.YouTube, 10, ct);
        var row = Assert.Single(targets);
        Assert.Equal(CookieProvider.YouTube, row.Provider);
        Assert.Equal(target, row.Target);
        Assert.Equal(2, row.FailureCount);
        Assert.Equal(first, row.FirstFailedAtUtc);
        Assert.Equal(second, row.LastFailedAtUtc);
        Assert.Null(row.LastCheckedAtUtc);

        await using (var context = await _factory.CreateDbContextAsync(ct))
        {
            Assert.Equal(2, await context.ProbeTargets.CountAsync(ct));
        }

        var counts = await store.GetCountsAsync(ct);
        Assert.Equal(1, counts[CookieProvider.YouTube]);
        Assert.Equal(1, counts[CookieProvider.YandexMusic]);
    }

    [Fact]
    public async Task RecordEnforcesHundredTargetsPerProviderEvictingOldestFailure()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateStore();
        await using (var context = await _factory.CreateDbContextAsync(ct))
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO youtube.cookie_probe_targets
                    (provider, target, failure_count, first_failed_at_utc, last_failed_at_utc)
                SELECT 'youtube', 'https://youtube.test/target/' || g, 1,
                    TIMESTAMPTZ '2026-01-01T00:00:00Z' + (g * interval '1 minute'),
                    TIMESTAMPTZ '2026-01-01T00:00:00Z' + (g * interval '1 minute')
                FROM generate_series(1, 100) AS g
                """,
                ct
            );
            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO youtube.cookie_probe_targets
                    (provider, target, failure_count, first_failed_at_utc, last_failed_at_utc)
                SELECT 'yandex-music', 'https://music.yandex.ru/album/1/track/' || g, 1,
                    TIMESTAMPTZ '2026-01-01T00:00:00Z' + (g * interval '1 minute'),
                    TIMESTAMPTZ '2026-01-01T00:00:00Z' + (g * interval '1 minute')
                FROM generate_series(1, 5) AS g
                """,
                ct
            );
        }

        var failedAt = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        await store.RecordFailureAsync(
            CookieProvider.YouTube,
            "https://youtube.test/new",
            failedAt,
            ct
        );

        var counts = await store.GetCountsAsync(ct);
        Assert.Equal(100, counts[CookieProvider.YouTube]);
        Assert.Equal(5, counts[CookieProvider.YandexMusic]);

        await using var verify = await _factory.CreateDbContextAsync(ct);
        var youtubeTargets = await verify
            .ProbeTargets.AsNoTracking()
            .Where(item => item.Provider == "youtube")
            .Select(item => item.Target)
            .ToListAsync(ct);
        Assert.Equal(100, youtubeTargets.Count);
        Assert.DoesNotContain("https://youtube.test/target/1", youtubeTargets);
        Assert.Contains("https://youtube.test/target/2", youtubeTargets);
        Assert.Contains("https://youtube.test/target/100", youtubeTargets);
        Assert.Contains("https://youtube.test/new", youtubeTargets);
        Assert.Equal(
            5,
            await verify.ProbeTargets.CountAsync(item => item.Provider == "yandex-music", ct)
        );
    }

    [Fact]
    public async Task ProbeRotationPrefersUncheckedThenOldestCheckedAndSupportsUpdateAndRemove()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateStore();
        var start = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        const string t1 = "https://youtube.test/1";
        const string t2 = "https://youtube.test/2";
        const string t3 = "https://youtube.test/3";
        const string t4 = "https://youtube.test/4";
        await store.RecordFailureAsync(CookieProvider.YouTube, t1, start, ct);
        await store.RecordFailureAsync(CookieProvider.YouTube, t2, start.AddMinutes(1), ct);
        await store.RecordFailureAsync(CookieProvider.YouTube, t3, start.AddMinutes(2), ct);
        await store.RecordFailureAsync(CookieProvider.YouTube, t4, start.AddMinutes(3), ct);
        await store.RecordFailureAsync(
            CookieProvider.YandexMusic,
            "https://music.yandex.ru/album/1/track/2",
            start,
            ct
        );

        await store.MarkCheckedAsync(CookieProvider.YouTube, t1, start.AddMinutes(10), ct);
        await store.MarkCheckedAsync(CookieProvider.YouTube, t2, start.AddMinutes(5), ct);

        var firstRotation = await store.GetForProbeAsync(CookieProvider.YouTube, 3, ct);
        Assert.Equal([t3, t4, t2], firstRotation.Select(item => item.Target).ToArray());

        await store.MarkCheckedAsync(CookieProvider.YouTube, t3, start.AddMinutes(20), ct);
        var secondRotation = await store.GetForProbeAsync(CookieProvider.YouTube, 3, ct);
        Assert.Equal([t4, t2, t1], secondRotation.Select(item => item.Target).ToArray());

        var checkedT3 = (await store.GetForProbeAsync(CookieProvider.YouTube, 10, ct)).Single(
            item => item.Target == t3
        );
        Assert.Equal(start.AddMinutes(20), checkedT3.LastCheckedAtUtc);
        Assert.Equal(start.AddMinutes(2), checkedT3.FirstFailedAtUtc);

        await store.RemoveAsync(CookieProvider.YouTube, t2, ct);
        await store.MarkCheckedAsync(CookieProvider.YouTube, "https://missing", start, ct);
        await store.RemoveAsync(CookieProvider.YouTube, "https://missing", ct);

        var remaining = await store.GetForProbeAsync(CookieProvider.YouTube, 10, ct);
        Assert.Equal([t4, t1, t3], remaining.Select(item => item.Target).ToArray());
        var counts = await store.GetCountsAsync(ct);
        Assert.Equal(3, counts[CookieProvider.YouTube]);
        Assert.Equal(1, counts[CookieProvider.YandexMusic]);
    }

    private PostgresCookieProbeTargetStore CreateStore()
    {
        var runner = new YouTubeCookiesMigrationRunner(
            _factory,
            NullLogger<YouTubeCookiesMigrationRunner>.Instance
        );

        return new PostgresCookieProbeTargetStore(_factory, runner);
    }
}
