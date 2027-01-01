using MARS.Shared.Constants.SoundRequest;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Support;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Хранилище отчётов браузера: только память, свежесть по TTL и защита от
/// устаревших отчётов при переключении вкладок.
/// </summary>
public class BrowserTrackStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 3, 15, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Newest_started_at_wins_and_stale_report_is_ignored()
    {
        var time = new ManualTimeProvider(Start);
        var store = new BrowserTrackStore(time);

        Assert.True(store.Report(Track("A", tabId: "tab-1", startedAt: 1000)));
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(store.Report(Track("B", tabId: "tab-2", startedAt: 2000)));
        Assert.False(store.Report(Track("C", tabId: "tab-1", startedAt: 1500)));

        var active = store.GetActive();
        Assert.NotNull(active);
        Assert.Equal("B", active!.Title);
        Assert.Equal(Start.AddSeconds(1).UtcDateTime.ToString("O"), active.ReportedAtUtc);
    }

    [Fact]
    public void Same_tab_keepalive_refreshes_ttl_and_position()
    {
        var time = new ManualTimeProvider(Start);
        var store = new BrowserTrackStore(time);

        Assert.True(store.Report(Track("A", tabId: "tab-1", startedAt: 1000, position: 5)));
        time.Advance(TimeSpan.FromSeconds(20));
        Assert.True(store.Report(Track("A", tabId: "tab-1", startedAt: 1000, position: 25)));
        time.Advance(TimeSpan.FromSeconds(20));

        var active = store.GetActive();
        Assert.NotNull(active);
        Assert.Equal(25, active!.PositionSeconds);
        Assert.Equal(Start.AddSeconds(20).UtcDateTime.ToString("O"), active.ReportedAtUtc);
    }

    [Fact]
    public void Clear_requires_matching_tab_and_started_at()
    {
        var time = new ManualTimeProvider(Start);
        var store = new BrowserTrackStore(time);
        store.Report(Track("A", tabId: "tab-1", startedAt: 1000));

        Assert.False(store.Clear("tab-2", 1000));
        Assert.False(store.Clear("tab-1", 999));
        Assert.False(store.Clear("tab-1", 1001));
        Assert.NotNull(store.GetActive());

        Assert.True(store.Clear("tab-1", 1000));
        Assert.Null(store.GetActive());
        Assert.False(store.Clear("tab-1", 1000));
    }

    [Fact]
    public void Report_is_fresh_up_to_ttl_and_expires_after_it()
    {
        var time = new ManualTimeProvider(Start);
        var store = new BrowserTrackStore(time);
        store.Report(Track("A"));

        time.Advance(TimeSpan.FromSeconds(BrowserTrackConstants.TtlSeconds));
        Assert.NotNull(store.GetActive());

        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Null(store.GetActive());
        Assert.True(store.RemoveExpired());
        Assert.Null(store.GetActive());
        Assert.False(store.RemoveExpired());
    }

    [Fact]
    public void Report_after_expiry_is_accepted_even_with_older_started_at()
    {
        var time = new ManualTimeProvider(Start);
        var store = new BrowserTrackStore(time);
        store.Report(Track("A", startedAt: 5000));

        time.Advance(TimeSpan.FromSeconds(BrowserTrackConstants.TtlSeconds + 1));

        Assert.True(store.Report(Track("B", startedAt: 1000)));
        Assert.Equal("B", store.GetActive()!.Title);
    }

    [Fact]
    public void Clear_does_not_hide_expiry_cleanup()
    {
        var time = new ManualTimeProvider(Start);
        var store = new BrowserTrackStore(time);
        store.Report(Track("A", tabId: "tab-1", startedAt: 1000));
        time.Advance(TimeSpan.FromSeconds(BrowserTrackConstants.TtlSeconds + 1));

        Assert.Null(store.GetActive());
        Assert.False(store.Clear("tab-1", 1000));
        Assert.True(store.RemoveExpired());
    }

    [Fact]
    public void New_store_has_no_previous_report()
    {
        var time = new ManualTimeProvider(Start);
        var first = new BrowserTrackStore(time);
        first.Report(Track("A"));

        var second = new BrowserTrackStore(time);

        Assert.Null(second.GetActive());
    }

    private static BrowserTrackReport Track(
        string title,
        string tabId = "tab-1",
        long startedAt = 1000,
        double position = 0
    ) =>
        new()
        {
            Source = BrowserTrackConstants.SourceYouTube,
            Title = title,
            Artist = "Artist",
            Album = "Album",
            ArtworkUrl = "https://example.test/art.jpg",
            Url = "https://example.test/watch?v=1",
            DurationSeconds = 180,
            PositionSeconds = position,
            Playing = true,
            TabId = tabId,
            StartedAt = startedAt,
        };
}
