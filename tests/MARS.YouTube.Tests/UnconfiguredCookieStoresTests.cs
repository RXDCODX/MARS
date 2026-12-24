using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Tests;

public class UnconfiguredCookieStoresTests
{
    [Fact]
    public async Task UserscriptStoreReportsNotConfigured()
    {
        var store = new UnconfiguredCookieUserscriptStore();
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetActiveAsync(ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.FindAsync(1, ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ListVisibleAsync(10, ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CreateAsync("content", 7, DateTimeOffset.UtcNow, false, 10, ct)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.SetPinnedAsync(1, true, ct)
        );
    }

    [Fact]
    public async Task EventStoreReportsNotConfigured()
    {
        var store = new UnconfiguredCookieEventStore();
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.AddAsync(
                new CookieEventEntry(
                    DateTimeOffset.UtcNow,
                    null,
                    "client",
                    "test",
                    "recorded",
                    "info",
                    "msg",
                    null,
                    null
                ),
                ct
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.QueryAsync(null, null, 10, ct)
        );
    }

    [Fact]
    public async Task ProbeTargetStoreReportsNotConfigured()
    {
        var store = new UnconfiguredCookieProbeTargetStore();
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RecordFailureAsync(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                DateTimeOffset.UtcNow,
                ct
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.GetForProbeAsync(CookieProvider.YouTube, 3, ct)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.MarkCheckedAsync(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                DateTimeOffset.UtcNow,
                ct
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RemoveAsync(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                ct
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetCountsAsync(ct));
    }
}
