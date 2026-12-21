using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class CookieEventRecorderTests
{
    [Fact]
    public async Task RecordsEntryInStore()
    {
        var store = new InMemoryCookieEventStore();
        var recorder = new CookieEventRecorder(store, NullLogger<CookieEventRecorder>.Instance);
        var entry = Entry();

        await recorder.RecordAsync(entry, TestContext.Current.CancellationToken);

        var stored = Assert.Single(store.Events);
        Assert.Equal("youtube", stored.Provider);
        Assert.Equal("manual", stored.Source);
        Assert.Equal("upload", stored.Action);
        Assert.Equal("saved", stored.Outcome);
        Assert.Equal("info", stored.Level);
        Assert.Equal(42, stored.DurationMs);
        Assert.Equal(3, stored.Revision);
    }

    [Fact]
    public async Task StorageFailureIsSwallowed()
    {
        var store = new InMemoryCookieEventStore { FailAdds = true };
        var recorder = new CookieEventRecorder(store, NullLogger<CookieEventRecorder>.Instance);

        await recorder.RecordAsync(Entry(), TestContext.Current.CancellationToken);

        Assert.Empty(store.Events);
    }

    private static CookieEventEntry Entry() =>
        new(
            new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero),
            "youtube",
            "manual",
            "upload",
            "saved",
            "info",
            "Cookies сохранены.",
            42,
            3
        );
}
