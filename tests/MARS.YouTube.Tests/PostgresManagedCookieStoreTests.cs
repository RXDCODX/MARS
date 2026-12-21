using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.Postgres;
using MARS.YouTube.Infrastructure.Postgres.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class PostgresManagedCookieStoreTests : IDisposable
{
    private readonly YouTubeCookiesTestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task MigrationCreatesSchemaAndStoresOnlyEncryptedPayload()
    {
        var store = CreateStore();
        var now = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);

        var saved = await store.SaveAsync(
            new NewManagedCookieJar(
                CookieProvider.YouTube,
                "encrypted-payload-not-plaintext",
                1,
                ["youtube.com"],
                now,
                now,
                "verified",
                "ok"
            ),
            TestContext.Current.CancellationToken
        );

        Assert.Equal(1, saved.Revision);
        Assert.Equal(now, saved.UpdatedAtUtc);

        await using var context = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        await using var connection = context.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """SELECT "ProtectedPayload", "DomainsSummary", "VerificationMessage" FROM youtube.cookie_jars""";
        await using var reader = await command.ExecuteReaderAsync(
            TestContext.Current.CancellationToken
        );

        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        var allText = reader.GetString(0) + reader.GetString(1) + reader.GetString(2);
        Assert.DoesNotContain("secret-cookie-value", allText, StringComparison.Ordinal);
        Assert.DoesNotContain("original-value", allText, StringComparison.Ordinal);
        Assert.Equal("encrypted-payload-not-plaintext", reader.GetString(0));
        Assert.Contains("youtube", reader.GetString(1));
        await reader.CloseAsync();
        await connection.CloseAsync();
        Assert.NotEmpty(context.Database.GetAppliedMigrations());
    }

    [Fact]
    public async Task RevisionPrefixUpdatesVerificationAndDelete()
    {
        var store = CreateStore();
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        var first = await store.SaveAsync(
            new NewManagedCookieJar(
                CookieProvider.YouTube,
                "payload-1",
                1,
                ["youtube.com"],
                now,
                now,
                "verified",
                "ok"
            ),
            ct
        );
        var second = await store.SaveAsync(
            new NewManagedCookieJar(
                CookieProvider.YouTube,
                "payload-2",
                1,
                ["youtube.com"],
                now.AddMinutes(1),
                now.AddMinutes(1),
                "verified",
                "ok"
            ),
            ct
        );

        Assert.Equal(1, first.Revision);
        Assert.Equal(2, second.Revision);

        var updated = await store.TryUpdateVerificationAsync(
            CookieProviderIdsConstants.YouTube,
            second.Revision,
            "rejected",
            "Проверка не пройдена.",
            null,
            ct
        );
        Assert.NotNull(updated);
        Assert.Equal(3, updated!.Revision);
        Assert.Equal("rejected", updated.VerificationStatus);
        Assert.Null(
            await store.TryUpdateVerificationAsync(
                CookieProviderIdsConstants.YouTube,
                second.Revision,
                "verified",
                "ok",
                now,
                ct
            )
        );

        Assert.False(
            await store.DeleteAsync(CookieProviderIdsConstants.YouTube, expectedRevision: 2, ct)
        );
        Assert.True(
            await store.DeleteAsync(CookieProviderIdsConstants.YouTube, expectedRevision: 3, ct)
        );
        Assert.Empty(await store.LoadAllAsync(ct));
    }

    [Fact]
    public async Task ConcurrentSavesNeverInterleavePayloadAndRevisionIncrements()
    {
        var store = CreateStore();
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);

        var results = await Task.WhenAll(
            Enumerable
                .Range(0, 4)
                .Select(index =>
                    store.SaveAsync(
                        new NewManagedCookieJar(
                            CookieProvider.YouTube,
                            $"complete-payload-{index}",
                            1,
                            ["youtube.com"],
                            now,
                            now,
                            "verified",
                            "ok"
                        ),
                        ct
                    )
                )
        );

        Assert.Equal([1, 2, 3, 4], results.Select(item => item.Revision).Order().ToArray());
        var row = Assert.Single(await store.LoadAllAsync(ct));
        Assert.Equal(4, row.Revision);
        Assert.Contains(
            row.EncryptedPayload,
            new[]
            {
                "complete-payload-0",
                "complete-payload-1",
                "complete-payload-2",
                "complete-payload-3",
            }
        );
    }

    private PostgresManagedCookieStore CreateStore()
    {
        var runner = new YouTubeCookiesMigrationRunner(
            _factory,
            NullLogger<YouTubeCookiesMigrationRunner>.Instance
        );

        return new PostgresManagedCookieStore(_factory, runner);
    }
}
