using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class CookieNotifierTests
{
    private readonly FakeCookieNotificationSender _sender = new();
    private readonly InMemoryCookieEventStore _eventStore = new();
    private readonly StubRuntime _runtime = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero)
    );

    [Fact]
    public async Task ValidationOutcomesDoNotNotifyExceptSuccessfulReset()
    {
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "rejected", "bad", ct);
        await notifier.HandleOutcomeAsync(
            CookieProvider.YouTube,
            "verification-unavailable",
            "timeout",
            ct
        );
        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "invalid", "bad", ct);

        Assert.Empty(_sender.Calls);
        Assert.Empty(_eventStore.Events);
    }

    [Fact]
    public async Task TrackFailureNotifiesWithCooldownWhenCookiesAreActive()
    {
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.NotifyTrackFailureAsync(
            CookieProvider.YouTube,
            "Sign in to confirm you're not a bot",
            ct
        );

        var call = Assert.Single(_sender.Calls);
        Assert.Equal([42L], call.ChatIds);
        Assert.Contains("YouTube", call.Text, StringComparison.Ordinal);
        Assert.Contains("не удалось получить трек", call.Text, StringComparison.Ordinal);
        Assert.Contains("not a bot", call.Text, StringComparison.Ordinal);
        Assert.Contains("userscript", call.Text, StringComparison.Ordinal);

        _time.Advance(TimeSpan.FromHours(11));
        await notifier.NotifyTrackFailureAsync(CookieProvider.YouTube, "still bad", ct);
        Assert.Single(_sender.Calls);
        Assert.Contains(
            _eventStore.Events,
            item => item.Outcome == "skipped" && item.Source == "telegram"
        );

        _time.Advance(TimeSpan.FromHours(1));
        await notifier.NotifyTrackFailureAsync(CookieProvider.YouTube, "still bad", ct);
        Assert.Equal(2, _sender.Calls.Count);
        Assert.Contains(_eventStore.Events, item => item.Outcome == "sent");
    }

    [Fact]
    public async Task TrackFailureDoesNotNotifyWithoutActiveCookies()
    {
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.NotifyTrackFailureAsync(CookieProvider.YouTube, "not a bot", ct);
        Assert.Empty(_sender.Calls);

        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        await notifier.NotifyTrackFailureAsync(CookieProvider.YandexMusic, "preview", ct);
        Assert.Empty(_sender.Calls);
        Assert.Empty(_eventStore.Events);
    }

    [Fact]
    public async Task EnvironmentFallbackCountsAsConfiguredCookies()
    {
        _runtime.Snapshot = Snapshot(environmentFallback: true);
        var notifier = CreateNotifier([42]);

        await notifier.NotifyTrackFailureAsync(
            CookieProvider.YouTube,
            "not a bot",
            TestContext.Current.CancellationToken
        );

        Assert.Single(_sender.Calls);
    }

    [Fact]
    public async Task VerifiedResetsCooldownAndProvidersAreIndependent()
    {
        _runtime.Snapshot = Snapshot(
            managedProvider: CookieProvider.YouTube,
            additionalManagedProvider: CookieProvider.YandexMusic
        );
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;

        await notifier.NotifyTrackFailureAsync(CookieProvider.YouTube, "bad", ct);
        await notifier.NotifyTrackFailureAsync(CookieProvider.YandexMusic, "preview", ct);
        Assert.Equal(2, _sender.Calls.Count);

        await notifier.NotifyTrackFailureAsync(CookieProvider.YouTube, "bad", ct);
        Assert.Equal(2, _sender.Calls.Count);

        await notifier.HandleOutcomeAsync(CookieProvider.YouTube, "verified", "ok", ct);
        await notifier.NotifyTrackFailureAsync(CookieProvider.YouTube, "bad", ct);
        Assert.Equal(3, _sender.Calls.Count);
    }

    [Fact]
    public async Task EmptyChatIdsRecordsSkippedAndDoesNotSend()
    {
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        var notifier = CreateNotifier([]);

        await notifier.NotifyTrackFailureAsync(
            CookieProvider.YouTube,
            "not a bot",
            TestContext.Current.CancellationToken
        );

        Assert.Empty(_sender.Calls);
        var skipped = Assert.Single(_eventStore.Events);
        Assert.Equal("skipped", skipped.Outcome);
        Assert.Contains("LogChatIds", skipped.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SenderFailureIsSwallowedAndRecorded()
    {
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        var notifier = CreateNotifier([42]);
        var ct = TestContext.Current.CancellationToken;
        _sender.Exception = new InvalidOperationException("grpc down");

        await notifier.NotifyTrackFailureAsync(CookieProvider.YouTube, "not a bot", ct);

        Assert.Contains(
            _eventStore.Events,
            item => item.Outcome == "failed" && item.Level == "warning"
        );
    }

    [Fact]
    public async Task NotificationDetailIsHtmlEncodedForTelegram()
    {
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        var notifier = CreateNotifier([42]);

        await notifier.NotifyTrackFailureAsync(
            CookieProvider.YouTube,
            "bad <cookies> & <b>value</b>",
            TestContext.Current.CancellationToken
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
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        var notifier = CreateNotifier([42]);
        var detail = "bad\u0001\n" + new string('x', 500);

        await notifier.NotifyTrackFailureAsync(
            CookieProvider.YouTube,
            detail,
            TestContext.Current.CancellationToken
        );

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
            _runtime,
            _time,
            NullLogger<CookieNotifier>.Instance
        );

    private static ManagedCookiesSnapshot Snapshot(
        CookieProvider? managedProvider = null,
        CookieProvider? additionalManagedProvider = null,
        bool environmentFallback = false
    )
    {
        var active = new HashSet<CookieProvider>();

        if (managedProvider is not null)
        {
            active.Add(managedProvider.Value);
        }

        if (additionalManagedProvider is not null)
        {
            active.Add(additionalManagedProvider.Value);
        }

        var providers = Enum.GetValues<CookieProvider>()
            .Select(provider =>
                active.Contains(provider)
                    ? new ManagedCookieProviderState(
                        provider,
                        true,
                        true,
                        1,
                        1,
                        ["youtube.com"],
                        null,
                        null,
                        "verified",
                        null
                    )
                    : ManagedCookieProviderState.Empty(provider)
            )
            .ToList();

        return new ManagedCookiesSnapshot(
            true,
            null,
            providers,
            HasManagedRows: active.Count > 0,
            HasUsableManagedRows: active.Count > 0,
            ActiveFileReady: active.Count > 0,
            EnvironmentFallbackConfigured: environmentFallback,
            EnvironmentCookiesFile: environmentFallback ? "/run/secrets/env-cookies.txt" : null,
            ProbeTargetCounts: Enum.GetValues<CookieProvider>()
                .ToDictionary(provider => provider, _ => 0)
        );
    }

    private sealed class StubRuntime : IManagedCookieRuntime
    {
        public ManagedCookiesSnapshot Snapshot { get; set; } = CookieNotifierTests.Snapshot();

        public ManagedCookiesSnapshot GetSnapshot() => Snapshot;

        public CookieSourceResolution Resolve() => new(CookieSourceKind.None, null);

        public Task RefreshAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void MarkDatabaseUnavailable() { }
    }
}
