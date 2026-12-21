using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class CookieNotifierTests
{
    private readonly FakeCookieNotificationSender _sender = new();
    private readonly InMemoryCookieEventStore _eventStore = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero)
    );

    [Fact]
    public async Task UnavailableNotifiesOnlyOnThirdConsecutiveFailureAndVerifiedResets()
    {
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.HandleOutcomeAsync(
            CookieProvider.YouTube,
            "verification-unavailable",
            "timeout",
            ct
        );
        await notifier.HandleOutcomeAsync(
            CookieProvider.YouTube,
            "verification-unavailable",
            "timeout",
            ct
        );

        Assert.Empty(_sender.Calls);
        Assert.Empty(_eventStore.Events);

        await notifier.HandleOutcomeAsync(
            CookieProvider.YouTube,
            "verification-unavailable",
            "timeout",
            ct
        );

        var call = Assert.Single(_sender.Calls);
        Assert.Equal([42L], call.ChatIds);
        Assert.Contains("YouTube", call.Text, StringComparison.Ordinal);
        Assert.Contains("3 раза подряд", call.Text, StringComparison.Ordinal);
        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "verified", "ok", ct);
        await notifier.HandleOutcomeAsync(
            CookieProvider.YouTube,
            "verification-unavailable",
            "timeout",
            ct
        );
        await notifier.HandleOutcomeAsync(
            CookieProvider.YouTube,
            "verification-unavailable",
            "timeout",
            ct
        );

        Assert.Single(_sender.Calls);
        await notifier.HandleOutcomeAsync(
            CookieProvider.YouTube,
            "verification-unavailable",
            "timeout",
            ct
        );
        Assert.Equal(2, _sender.Calls.Count);
        var sentEvents = _eventStore.Events.Where(item => item.Outcome == "sent").ToList();
        Assert.Equal(2, sentEvents.Count);
        var sentEvent = sentEvents[0];
        Assert.Equal("telegram", sentEvent.Source);
        Assert.Equal("notify", sentEvent.Action);
        Assert.Equal("youtube", sentEvent.Provider);
    }

    [Fact]
    public async Task RejectedNotifiesImmediatelyAndRespectsTwelveHourCooldown()
    {
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad cookies", ct);
        Assert.Single(_sender.Calls);

        _time.Advance(TimeSpan.FromHours(11));
        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad cookies", ct);
        Assert.Single(_sender.Calls);
        Assert.Contains(
            _eventStore.Events,
            item => item.Outcome == "skipped" && item.Source == "telegram"
        );

        _time.Advance(TimeSpan.FromHours(1));
        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad cookies", ct);
        Assert.Equal(2, _sender.Calls.Count);
    }

    [Fact]
    public async Task VerifiedResetsCooldownAndProvidersAreIndependent()
    {
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad", ct);
        await notifier.HandleOutcomeAsync(CookieProvider.YandexMusic, "rejected", "bad", ct);
        Assert.Equal(2, _sender.Calls.Count);

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad", ct);
        Assert.Equal(2, _sender.Calls.Count);

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "verified", "ok", ct);
        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad", ct);
        Assert.Equal(3, _sender.Calls.Count);
    }

    [Fact]
    public async Task InvalidAndStorageUnavailableOutcomesDoNotNotify()
    {
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "invalid", "bad", ct);
        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "storage-unavailable", "db", ct);

        Assert.Empty(_sender.Calls);
        Assert.Empty(_eventStore.Events);
    }

    [Fact]
    public async Task EmptyChatIdsRecordsSkippedAndDoesNotSend()
    {
        var notifier = CreateNotifier([]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad", ct);

        Assert.Empty(_sender.Calls);
        var skipped = Assert.Single(_eventStore.Events);
        Assert.Equal("skipped", skipped.Outcome);
        Assert.Contains("LogChatIds", skipped.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SenderFailureIsSwallowedAndRecorded()
    {
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;
        _sender.Result = false;

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad", ct);
        Assert.Contains(_eventStore.Events, item => item.Outcome == "failed");

        _sender.Exception = new InvalidOperationException("grpc down");
        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad", ct);

        Assert.Contains(
            _eventStore.Events,
            item => item.Outcome == "failed" && item.Level == "warning"
        );
    }

    [Fact]
    public async Task NotificationDetailIsHtmlEncodedForTelegram()
    {
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.HandleOutcomeAsync(
            CookieProvider.YouTube,
            "rejected",
            "bad <cookies> & <b>value</b>",
            ct
        );

        var text = Assert.Single(_sender.Calls).Text;
        Assert.DoesNotContain("<cookies>", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", text, StringComparison.Ordinal);
        Assert.Contains("&lt;cookies&gt;", text, StringComparison.Ordinal);
        Assert.Contains("&amp;", text, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;value&lt;/b&gt;", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NotificationTextSanitizesControlCharactersAndTruncatesDetail()
    {
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;
        var detail = "bad\u0001\n" + new string('x', 500);

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", detail, ct);

        var text = Assert.Single(_sender.Calls).Text;
        Assert.DoesNotContain('\u0001', text);
        Assert.True(text.Length < 500);
        Assert.Contains("userscript", text, StringComparison.Ordinal);
    }

    private CookieNotifier CreateNotifier(long[] chatIds) =>
        new(
            _sender,
            Options.Create(new CookieNotificationOptions { LogChatIds = chatIds }),
            new CookieEventRecorder(_eventStore, NullLogger<CookieEventRecorder>.Instance),
            _time,
            NullLogger<CookieNotifier>.Instance
        );
}
