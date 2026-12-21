using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.Postgres;
using MARS.YouTube.Infrastructure.Postgres.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class PostgresCookieEventStoreTests : IDisposable
{
    private readonly YouTubeCookiesTestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task AddAndQueryFilterOrderAndMapFields()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateStore();
        var now = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);

        await store.AddAsync(Entry(now, "youtube", "manual", "upload", "saved", 15, 2), ct);
        await store.AddAsync(
            Entry(
                now.AddMinutes(1),
                "yandex-music",
                "client",
                "sync-rejected",
                "warning",
                null,
                null
            ),
            ct
        );
        await store.AddAsync(
            Entry(now.AddMinutes(2), "youtube", "userscript", "sync", "rejected", 40, null),
            ct
        );

        var all = await store.QueryAsync(null, null, 10, ct);
        Assert.Equal(3, all.Count);
        Assert.Equal("sync", all[0].Action);
        Assert.Equal("sync-rejected", all[1].Action);
        Assert.Equal("upload", all[2].Action);
        Assert.Equal(3, all[0].Id);
        Assert.Equal(now.AddMinutes(2), all[0].OccurredAtUtc);
        Assert.Equal(40, all[0].DurationMs);
        Assert.Null(all[0].Revision);
        Assert.Equal("youtube", all[2].Provider);
        Assert.Equal(15, all[2].DurationMs);
        Assert.Equal(2, all[2].Revision);
        Assert.Equal("saved", all[2].Outcome);
        Assert.Equal("info", all[2].Level);
        Assert.Equal("message", all[2].Message);

        var youtube = await store.QueryAsync("youtube", null, 10, ct);
        Assert.Equal(2, youtube.Count);
        Assert.All(youtube, item => Assert.Equal("youtube", item.Provider));

        var client = await store.QueryAsync(null, "client", 10, ct);
        Assert.Single(client);
        Assert.Equal("yandex-music", client[0].Provider);

        var limited = await store.QueryAsync(null, null, 1, ct);
        Assert.Single(limited);
    }

    [Fact]
    public async Task PruneRemovesEventsOlderThanThirtyDaysAndBeyondMaxRows()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateStore();
        await using (var context = await _factory.CreateDbContextAsync(ct))
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO youtube.cookie_events (occurred_at_utc, provider, source, action, outcome, level, message)
                VALUES ('2026-01-01T00:00:00Z', 'youtube', 'manual', 'old', 'saved', 'info', 'old-event')
                """,
                ct
            );
            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO youtube.cookie_events (occurred_at_utc, provider, source, action, outcome, level, message)
                SELECT now() - ((g % 20) * interval '1 minute'), 'youtube', 'client', 'bulk', 'recorded', 'info', 'bulk-' || g
                FROM generate_series(1, 5001) AS g
                """,
                ct
            );
        }

        var now = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        await store.AddAsync(Entry(now, "youtube", "userscript", "sync", "saved", 5, null), ct);

        await using var verify = await _factory.CreateDbContextAsync(ct);
        Assert.Equal(5000, await verify.CookieEvents.CountAsync(ct));
        Assert.False(await verify.CookieEvents.AnyAsync(item => item.Action == "old", ct));
        Assert.True(await verify.CookieEvents.AnyAsync(item => item.Action == "sync", ct));
        Assert.True(await verify.CookieEvents.AnyAsync(item => item.Id == 1, ct) == false);
    }

    private PostgresCookieEventStore CreateStore()
    {
        var runner = new YouTubeCookiesMigrationRunner(
            _factory,
            NullLogger<YouTubeCookiesMigrationRunner>.Instance
        );

        return new PostgresCookieEventStore(
            _factory,
            runner,
            NullLogger<PostgresCookieEventStore>.Instance
        );
    }

    private static CookieEventEntry Entry(
        DateTimeOffset occurredAt,
        string? provider,
        string source,
        string action,
        string outcome,
        int? durationMs,
        int? revision
    ) =>
        new(occurredAt, provider, source, action, outcome, "info", "message", durationMs, revision);
}
