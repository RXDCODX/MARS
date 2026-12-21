using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.Postgres;
using MARS.YouTube.Infrastructure.Postgres.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class PostgresCookieUserscriptStoreTests : IDisposable
{
    private readonly YouTubeCookiesTestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task MigrationUsesSnakeCaseColumnsAndPruningKeepsPinnedAndLatestTen()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = CreateStore();
        await using (var context = await _factory.CreateDbContextAsync(ct))
        {
            Assert.Equal(0, await context.UserscriptRevisions.CountAsync(ct));
        }

        var now = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        var first = await store.CreateAsync("v1", 2, now, true, 10, ct);
        Assert.Equal(1, first.Created.Revision);
        Assert.True(first.Created.IsPinned);
        Assert.Equal(now, first.Created.CreatedAtUtc);
        Assert.Empty(first.Pruned);

        UserscriptRevisionCreateResult? last = null;

        for (var revision = 2; revision <= 12; revision++)
        {
            last = await store.CreateAsync(
                $"v{revision}",
                $"v{revision}".Length,
                now.AddMinutes(revision),
                false,
                10,
                ct
            );
        }

        Assert.NotNull(last);
        Assert.Equal(12, last!.Created.Revision);
        var pruned = Assert.Single(last.Pruned);
        Assert.Equal(2, pruned.Revision);

        Assert.Equal(12, (await store.GetActiveAsync(ct))!.Revision);
        Assert.Equal("v1", (await store.FindAsync(1, ct))!.Content);
        Assert.Null(await store.FindAsync(2, ct));
        Assert.Null(await store.FindAsync(999, ct));
        Assert.Null(await store.SetPinnedAsync(999, true, ct));

        var visible = await store.ListVisibleAsync(10, ct);
        Assert.Equal(11, visible.Count);
        Assert.Equal(12, visible[0].Revision);
        Assert.Contains(visible, item => item.Revision == 1 && item.IsPinned);

        var unpinned = await store.SetPinnedAsync(1, false, ct);
        Assert.NotNull(unpinned);
        Assert.False(unpinned!.IsPinned);
        Assert.Equal(10, (await store.ListVisibleAsync(10, ct)).Count);
        Assert.NotNull(await store.FindAsync(1, ct));

        var next = await store.CreateAsync("v13", 3, now.AddMinutes(13), false, 10, ct);
        Assert.Equal([1, 3], next.Pruned.Select(item => item.Revision).Order().ToArray());
        Assert.Equal(10, (await store.ListVisibleAsync(10, ct)).Count);
        Assert.Null(await store.FindAsync(1, ct));

        await using var verifyContext = await _factory.CreateDbContextAsync(ct);
        await using var connection = verifyContext.Database.GetDbConnection();
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """SELECT revision, content, size_bytes, created_at_utc, is_pinned FROM youtube.userscript_revisions ORDER BY revision LIMIT 1""";
        await using var reader = await command.ExecuteReaderAsync(ct);
        Assert.True(await reader.ReadAsync(ct));
        Assert.Equal(4, reader.GetInt32(0));
        Assert.Equal("v4", reader.GetString(1));
        Assert.Equal(2, reader.GetInt32(2));
        Assert.Equal(
            now.AddMinutes(4),
            new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(3), DateTimeKind.Utc))
        );
        Assert.False(reader.GetBoolean(4));
    }

    private PostgresCookieUserscriptStore CreateStore()
    {
        var runner = new YouTubeCookiesMigrationRunner(
            _factory,
            NullLogger<YouTubeCookiesMigrationRunner>.Instance
        );

        return new PostgresCookieUserscriptStore(_factory, runner);
    }
}
