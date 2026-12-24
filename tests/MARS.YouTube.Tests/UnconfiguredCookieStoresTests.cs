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
            store.RecordCheckResultAsync(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                DateTimeOffset.UtcNow,
                CookieProbeOutcome.Rejected,
                "message",
                ct
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.GetAllAsync(CookieProvider.YouTube, ct)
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

    [Fact]
    public async Task UserscriptStateStoreReportsNotConfigured()
    {
        var store = new UnconfiguredCookieUserscriptStateStore();
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetAllAsync(ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RecordHeartbeatAsync(
                CookieProvider.YouTube,
                DateTimeOffset.UtcNow,
                "heartbeat",
                "1.1.4",
                0,
                ct
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RecordClientLogAsync(
                CookieProvider.YouTube,
                DateTimeOffset.UtcNow,
                "info",
                "test",
                "msg",
                "1.1.4",
                0,
                ct
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RecordVersionAsync(CookieProvider.YouTube, "1.1.4", 0, ct)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RecordSyncAsync(
                new CookieSyncAttempt(
                    CookieProvider.YouTube,
                    DateTimeOffset.UtcNow,
                    "saved",
                    "msg",
                    1,
                    ["youtube.com"],
                    1,
                    1,
                    true
                ),
                ct
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RecordUserscriptHeartbeatAsync(
                CookieProvider.YouTube,
                DateTimeOffset.UtcNow,
                "heartbeat",
                "1.1.4",
                0,
                ["gm-cookie"],
                ct
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RequestSyncAsync(CookieProvider.YouTube, DateTimeOffset.UtcNow, ct)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RequestPingAsync(CookieProvider.YouTube, DateTimeOffset.UtcNow, ct)
        );
    }

    [Fact]
    public async Task ProbeStateStoreReportsNotConfigured()
    {
        var store = new UnconfiguredCookieProbeStateStore();
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetAllAsync(ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RecordAsync(
                new CookieProbeState(
                    CookieProvider.YouTube,
                    DateTimeOffset.UtcNow,
                    "manual",
                    "active",
                    "verified",
                    null,
                    null,
                    null
                ),
                ct
            )
        );
    }
}
