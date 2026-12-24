using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class CookieLogsServiceTests
{
    private readonly InMemoryCookieEventStore _store = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero)
    );

    [Fact]
    public async Task ClientLogMapsLevelsOutcomesAndSanitizesMessage()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;

        var info = await service.RecordClientLogAsync(
            new CookieClientLogRequest(null, "INFO", "sync-started", "  started  "),
            ct
        );
        var warning = await service.RecordClientLogAsync(
            new CookieClientLogRequest("YouTube", " warning ", "sync-rejected", "bad\u0001\nline"),
            ct
        );
        var error = await service.RecordClientLogAsync(
            new CookieClientLogRequest("yandex-music", "error", "sync-failed", "boom"),
            ct
        );

        Assert.True(info.Success);
        Assert.True(warning.Success);
        Assert.True(error.Success);
        var events = _store.Events;
        Assert.Equal(3, events.Count);
        Assert.Null(events[0].Provider);
        Assert.Equal("recorded", events[0].Outcome);
        Assert.Equal("info", events[0].Level);
        Assert.Equal("started", events[0].Message);
        Assert.Equal("youtube", events[1].Provider);
        Assert.Equal("warning", events[1].Outcome);
        Assert.Equal("bad  line", events[1].Message);
        Assert.Equal("yandex-music", events[2].Provider);
        Assert.Equal("failed", events[2].Outcome);
        Assert.Equal("error", events[2].Level);
        Assert.All(events, item => Assert.Equal("client", item.Source));
    }

    [Fact]
    public async Task ClientLogTruncatesLongMessage()
    {
        var service = CreateService();
        var longMessage = new string('x', 1200);

        var result = await service.RecordClientLogAsync(
            new CookieClientLogRequest("youtube", "info", "long", longMessage),
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.Equal(
            UserscriptPolicy.MaxClientLogMessageLength,
            Assert.Single(_store.Events).Message.Length
        );
    }

    [Theory]
    [InlineData("unknown", "info", "valid", "msg")]
    [InlineData("youtube", "debug", "valid", "msg")]
    [InlineData("youtube", "info", "BadAction", "msg")]
    [InlineData("youtube", "info", "1invalid", "msg")]
    [InlineData("youtube", "info", "", "msg")]
    [InlineData("youtube", "info", "valid", "   ")]
    [InlineData("youtube", "info", "valid", null)]
    public async Task ClientLogRejectsInvalidValues(
        string? provider,
        string level,
        string action,
        string? message
    )
    {
        var service = CreateService();

        var result = await service.RecordClientLogAsync(
            new CookieClientLogRequest(provider, level, action, message!),
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
        Assert.Empty(_store.Events);
    }

    [Fact]
    public async Task ClientLogRejectsNullRequest()
    {
        var service = CreateService();

        var result = await service.RecordClientLogAsync(
            null,
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
    }

    [Fact]
    public async Task ClientLogRecordingFailureStillReturnsSuccess()
    {
        _store.FailAdds = true;
        var service = CreateService();

        var result = await service.RecordClientLogAsync(
            new CookieClientLogRequest("youtube", "info", "valid", "msg"),
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
    }

    [Fact]
    public async Task GetLogsNormalizesFiltersAndClampsLimit()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;
        await service.RecordClientLogAsync(
            new CookieClientLogRequest("youtube", "info", "first", "one"),
            ct
        );
        await service.RecordClientLogAsync(
            new CookieClientLogRequest("yandex-music", "warning", "second", "two"),
            ct
        );

        var defaultLimit = await service.GetLogsAsync("YouTube", " client ", null, ct);
        Assert.True(defaultLimit.Success);
        Assert.Equal("youtube", _store.LastProvider);
        Assert.Equal("client", _store.LastSource);
        Assert.Equal(UserscriptPolicy.DefaultLogLimit, _store.LastLimit);
        Assert.Single(defaultLimit.Result!);
        Assert.Equal("first", defaultLimit.Result![0].Action);

        await service.GetLogsAsync(null, null, 0, ct);
        Assert.Equal(UserscriptPolicy.DefaultLogLimit, _store.LastLimit);

        await service.GetLogsAsync(null, null, 1000, ct);
        Assert.Equal(UserscriptPolicy.MaxLogLimit, _store.LastLimit);

        await service.GetLogsAsync("yandex-music", null, 5, ct);
        Assert.Equal(5, _store.LastLimit);
        Assert.Equal("yandex-music", _store.LastProvider);
    }

    [Fact]
    public async Task GetLogsRejectsUnknownProviderAndLongSource()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;

        var unknown = await service.GetLogsAsync("unknown", null, null, ct);
        var longSource = await service.GetLogsAsync(null, new string('s', 33), null, ct);

        Assert.False(unknown.Success);
        Assert.False(longSource.Success);
    }

    [Fact]
    public async Task GetLogsFailureReturnsFailEnvelope()
    {
        _store.FailQueries = true;
        var service = CreateService();

        var result = await service.GetLogsAsync(
            null,
            null,
            null,
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetLogsMapsStoredEventFields()
    {
        var service = CreateService();
        var ct = TestContext.Current.CancellationToken;
        await _store.AddAsync(
            new CookieEventEntry(
                _time.GetUtcNow(),
                "youtube",
                "userscript",
                "sync",
                "saved",
                "info",
                "Cookies проверены.",
                123,
                7
            ),
            ct
        );

        var result = await service.GetLogsAsync("youtube", "userscript", 10, ct);

        var dto = Assert.Single(result.Result!);
        Assert.Equal(1, dto.Id);
        Assert.Equal(_time.GetUtcNow(), dto.OccurredAtUtc);
        Assert.Equal("youtube", dto.Provider);
        Assert.Equal("userscript", dto.Source);
        Assert.Equal("sync", dto.Action);
        Assert.Equal("saved", dto.Outcome);
        Assert.Equal("info", dto.Level);
        Assert.Equal("Cookies проверены.", dto.Message);
        Assert.Equal(123, dto.DurationMs);
        Assert.Equal(7, dto.Revision);
    }

    [Fact]
    public async Task HeartbeatUpdatesUserscriptStateOnlyAndSkipsEventLog()
    {
        var stateStore = new InMemoryCookieUserscriptStateStore();
        var service = CreateService(stateStore);
        var ct = TestContext.Current.CancellationToken;

        var result = await service.RecordClientLogAsync(
            new CookieClientLogRequest(
                "youtube",
                "info",
                "heartbeat",
                "Userscript активен.",
                "1.1.4",
                4
            ),
            ct
        );

        Assert.True(result.Success);
        Assert.Empty(_store.Events);
        var state = Assert.Single(stateStore.Rows);
        Assert.Equal(CookieProvider.YouTube, state.Provider);
        Assert.Equal(_time.GetUtcNow(), state.LastSeenAtUtc);
        Assert.Equal("heartbeat", state.LastSeenKind);
        Assert.Equal("1.1.4", state.LoaderVersion);
        Assert.Equal(4, state.ScriptRevision);
        Assert.Null(state.LastClientLogAtUtc);
        Assert.Null(state.LastClientLogLevel);
    }

    [Fact]
    public async Task RegularClientLogUpdatesStateAndWritesEvent()
    {
        var stateStore = new InMemoryCookieUserscriptStateStore();
        var service = CreateService(stateStore);
        var ct = TestContext.Current.CancellationToken;

        var result = await service.RecordClientLogAsync(
            new CookieClientLogRequest(
                "youtube",
                "error",
                "runtime-exec-failed",
                "boom",
                " 1.1.4 ",
                2
            ),
            ct
        );

        Assert.True(result.Success);
        var state = Assert.Single(stateStore.Rows);
        Assert.Equal(_time.GetUtcNow(), state.LastSeenAtUtc);
        Assert.Equal("runtime-exec-failed", state.LastSeenKind);
        Assert.Equal("1.1.4", state.LoaderVersion);
        Assert.Equal(2, state.ScriptRevision);
        Assert.Equal(_time.GetUtcNow(), state.LastClientLogAtUtc);
        Assert.Equal("error", state.LastClientLogLevel);
        Assert.Equal("runtime-exec-failed", state.LastClientLogAction);
        Assert.Equal("boom", state.LastClientLogMessage);
        var eventEntry = Assert.Single(_store.Events);
        Assert.Equal("failed", eventEntry.Outcome);
    }

    [Fact]
    public async Task StateStoreFailureStillReturnsSuccessAndLogsWarning()
    {
        var stateStore = new InMemoryCookieUserscriptStateStore { FailWrites = true };
        var service = CreateService(stateStore);

        var heartbeat = await service.RecordClientLogAsync(
            new CookieClientLogRequest("youtube", "info", "heartbeat", "alive"),
            TestContext.Current.CancellationToken
        );
        var log = await service.RecordClientLogAsync(
            new CookieClientLogRequest("youtube", "warning", "sync-failed", "oops"),
            TestContext.Current.CancellationToken
        );

        Assert.True(heartbeat.Success);
        Assert.True(log.Success);
        var eventEntry = Assert.Single(_store.Events);
        Assert.Equal("sync-failed", eventEntry.Action);
    }

    [Fact]
    public async Task HeartbeatRecordsFilteredCapabilitiesAndReturnsPendingSync()
    {
        var stateStore = new InMemoryCookieUserscriptStateStore();
        var service = CreateService(stateStore);
        var ct = TestContext.Current.CancellationToken;

        var request = await service.RequestUserscriptSyncAsync("youtube", ct);
        var result = await service.RecordUserscriptHeartbeatAsync(
            new CookieUserscriptHeartbeatRequest(
                " YouTube ",
                " 1.1.4 ",
                4,
                ["unknown", "gm-set-value", "gm-cookie", "gm-cookie"]
            ),
            ct
        );

        Assert.True(request.Success);
        Assert.True(result.Success);
        Assert.True(result.Result!.SyncRequested);
        var state = Assert.Single(stateStore.Rows);
        Assert.Equal(CookieProvider.YouTube, state.Provider);
        Assert.Equal(_time.GetUtcNow(), state.LastSeenAtUtc);
        Assert.Equal("heartbeat", state.LastSeenKind);
        Assert.Equal("1.1.4", state.LoaderVersion);
        Assert.Equal(4, state.ScriptRevision);
        Assert.Equal(["gm-cookie", "gm-set-value"], state.Capabilities);
        Assert.Equal(_time.GetUtcNow(), state.CapabilitiesUpdatedAtUtc);
        Assert.True(state.SyncRequestPending);
    }

    [Fact]
    public async Task HeartbeatWithoutCapabilitiesPreservesThemAndClearsPendingSyncAfterSync()
    {
        var stateStore = new InMemoryCookieUserscriptStateStore();
        var service = CreateService(stateStore);
        var ct = TestContext.Current.CancellationToken;
        var firstSeenAt = _time.GetUtcNow();

        await service.RecordUserscriptHeartbeatAsync(
            new CookieUserscriptHeartbeatRequest(
                "youtube",
                "1.1.4",
                1,
                ["gm-cookie", "gm-xmlhttp-request", "gm-get-value", "gm-set-value"]
            ),
            ct
        );
        _time.Advance(TimeSpan.FromSeconds(10));
        await service.RequestUserscriptSyncAsync("youtube", ct);
        _time.Advance(TimeSpan.FromSeconds(10));
        await stateStore.RecordSyncAsync(
            new CookieSyncAttempt(
                CookieProvider.YouTube,
                _time.GetUtcNow(),
                "saved",
                "ok",
                1,
                ["youtube.com"],
                1,
                1,
                true
            ),
            ct
        );
        _time.Advance(TimeSpan.FromSeconds(10));

        var result = await service.RecordUserscriptHeartbeatAsync(
            new CookieUserscriptHeartbeatRequest("youtube", "1.1.4", 1, null),
            ct
        );

        Assert.True(result.Success);
        Assert.False(result.Result!.SyncRequested);
        var state = Assert.Single(stateStore.Rows);
        Assert.Equal(
            ["gm-cookie", "gm-xmlhttp-request", "gm-get-value", "gm-set-value"],
            state.Capabilities
        );
        Assert.Equal(firstSeenAt, state.CapabilitiesUpdatedAtUtc);
        Assert.Equal(_time.GetUtcNow(), state.LastSeenAtUtc);
    }

    [Fact]
    public async Task HeartbeatRejectsMissingOrUnknownProvider()
    {
        var stateStore = new InMemoryCookieUserscriptStateStore();
        var service = CreateService(stateStore);
        var ct = TestContext.Current.CancellationToken;

        var nullRequest = await service.RecordUserscriptHeartbeatAsync(null, ct);
        var emptyProvider = await service.RecordUserscriptHeartbeatAsync(
            new CookieUserscriptHeartbeatRequest(" "),
            ct
        );
        var unknown = await service.RecordUserscriptHeartbeatAsync(
            new CookieUserscriptHeartbeatRequest("unknown"),
            ct
        );

        Assert.False(nullRequest.Success);
        Assert.False(emptyProvider.Success);
        Assert.False(unknown.Success);
        Assert.Empty(stateStore.Rows);
    }

    [Fact]
    public async Task HeartbeatStorageFailureReturnsSuccessWithNoSyncRequest()
    {
        var stateStore = new InMemoryCookieUserscriptStateStore { FailWrites = true };
        var service = CreateService(stateStore);

        var result = await service.RecordUserscriptHeartbeatAsync(
            new CookieUserscriptHeartbeatRequest("youtube"),
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.False(result.Result!.SyncRequested);
    }

    [Fact]
    public async Task AdminUserscriptCommandsSetRequestsAndValidateProvider()
    {
        var stateStore = new InMemoryCookieUserscriptStateStore();
        var service = CreateService(stateStore);
        var ct = TestContext.Current.CancellationToken;
        var requestedAt = _time.GetUtcNow();

        var sync = await service.RequestUserscriptSyncAsync("youtube", ct);
        var ping = await service.RequestUserscriptPingAsync("yandex-music", ct);
        var unknown = await service.RequestUserscriptSyncAsync("unknown", ct);
        var unknownPing = await service.RequestUserscriptPingAsync("unknown", ct);

        Assert.True(sync.Success);
        Assert.True(ping.Success);
        Assert.False(unknown.Success);
        Assert.False(unknownPing.Success);
        var youtube = Assert.Single(
            stateStore.Rows,
            item => item.Provider == CookieProvider.YouTube
        );
        var yandex = Assert.Single(
            stateStore.Rows,
            item => item.Provider == CookieProvider.YandexMusic
        );
        Assert.Equal(requestedAt, youtube.SyncRequestedAtUtc);
        Assert.Null(youtube.PingRequestedAtUtc);
        Assert.Equal(requestedAt, yandex.PingRequestedAtUtc);
        Assert.Null(yandex.SyncRequestedAtUtc);

        stateStore.FailWrites = true;
        var failed = await service.RequestUserscriptPingAsync("youtube", ct);
        Assert.False(failed.Success);
        Assert.False(string.IsNullOrWhiteSpace(failed.ErrorMessage));
    }

    private CookieLogsService CreateService(
        InMemoryCookieUserscriptStateStore? userscriptStateStore = null
    ) =>
        new(
            _store,
            new CookieEventRecorder(_store, NullLogger<CookieEventRecorder>.Instance),
            _time,
            NullLogger<CookieLogsService>.Instance,
            userscriptStateStore
        );
}
