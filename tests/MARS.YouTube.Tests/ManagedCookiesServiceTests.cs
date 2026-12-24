using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Cookies;
using MARS.YouTube.Tests.Fakes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class ManagedCookiesServiceTests : IDisposable
{
    private const string YoutubeCookie =
        ".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\toriginal-value";

    private readonly TemporaryDirectory _directory = new();
    private readonly InMemoryManagedCookieStore _store = new();
    private readonly StubCookieLiveProbe _probe = new();
    private readonly RecordingBusinessActivityLogger _activity = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero)
    );

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task SuccessfulUploadEncryptsSavesAndActivatesCookies()
    {
        var (service, options, _) = CreateService();

        var result = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal("saved", result.Outcome);
        var row = Assert.Single(_store.Rows);
        Assert.Equal(CookieProvider.YouTube, row.Provider);
        Assert.Equal(1, row.Revision);
        Assert.Equal(1, row.CookieCount);
        Assert.Equal(["youtube.com"], row.Domains);
        Assert.DoesNotContain("original-value", row.EncryptedPayload, StringComparison.Ordinal);
        Assert.DoesNotContain("SID", row.EncryptedPayload, StringComparison.Ordinal);
        Assert.Equal("verified", row.VerificationStatus);
        Assert.NotNull(row.VerifiedAtUtc);
        Assert.True(File.Exists(options.ActiveManagedCookiesFile));
        Assert.Contains(
            "original-value",
            await File.ReadAllTextAsync(
                options.ActiveManagedCookiesFile,
                TestContext.Current.CancellationToken
            )
        );

        var youtube = result.Status.Providers.Single(item => item.Provider == "youtube");
        Assert.True(youtube.Configured);
        Assert.True(youtube.Active);
        Assert.Equal("managed", youtube.Source);
        Assert.Equal(1, youtube.Revision);
        Assert.Equal(1, youtube.CookieCount);
        Assert.Equal(["youtube.com"], youtube.Domains);
        Assert.Equal("verified", youtube.VerificationStatus);
        Assert.Contains(_activity.Activities, item => item.Action == "cookies-saved");
    }

    [Fact]
    public async Task SecondUploadReplacesWholeJarAndIncrementsRevision()
    {
        var (service, options, _) = CreateService();
        await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );

        var result = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\treplaced-value"),
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Succeeded, result.Message);
        var row = Assert.Single(_store.Rows);
        Assert.Equal(2, row.Revision);
        var active = await File.ReadAllTextAsync(
            options.ActiveManagedCookiesFile,
            TestContext.Current.CancellationToken
        );
        Assert.Contains("replaced-value", active);
        Assert.DoesNotContain("original-value", active);
    }

    [Fact]
    public async Task RejectedProbeDoesNotSave()
    {
        _probe.Result = new CookieProbeResult(
            CookieProbeOutcome.Rejected,
            "Проверка cookies отклонена."
        );
        var (service, _, _) = CreateService();

        var result = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Succeeded);
        Assert.Equal("rejected", result.Outcome);
        Assert.Empty(_store.Rows);
        Assert.Single(_probe.Calls);
    }

    [Fact]
    public async Task ProbeUnavailableDoesNotSaveAndIsReportedHonestly()
    {
        _probe.Result = new CookieProbeResult(
            CookieProbeOutcome.Unavailable,
            "Проверка cookies не завершилась за отведённое время."
        );
        var (service, _, _) = CreateService();

        var result = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Succeeded);
        Assert.Equal("verification-unavailable", result.Outcome);
        Assert.Contains("не завершилась", result.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Rows);
    }

    [Fact]
    public async Task MalformedOrForeignFileDoesNotCallProbeOrSave()
    {
        var (service, _, _) = CreateService();

        var malformed = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream("broken line"),
            TestContext.Current.CancellationToken
        );
        var foreign = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream("example.com\tTRUE\t/\tTRUE\t1\tSID\t1"),
            TestContext.Current.CancellationToken
        );

        Assert.False(malformed.Succeeded);
        Assert.Equal("invalid", malformed.Outcome);
        Assert.False(foreign.Succeeded);
        Assert.Equal("invalid", foreign.Outcome);
        Assert.Empty(_probe.Calls);
        Assert.Empty(_store.Rows);
    }

    [Fact]
    public async Task TruncatedRequestBodyIsInvalidWithoutProbeOrSave()
    {
        var (service, _, _) = CreateService();

        var result = await service.SyncAsync(
            CookieProviderIdsConstants.YouTube,
            new TruncatedBodyStream(),
            loaderVersion: null,
            scriptRevision: null,
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Succeeded);
        Assert.Equal("invalid", result.Outcome);
        Assert.Contains("прочитать", result.Message, StringComparison.Ordinal);
        Assert.Empty(_probe.Calls);
        Assert.Empty(_store.Rows);
    }

    [Fact]
    public async Task DeleteRestoresEnvironmentFallback()
    {
        var (service, options, _) = CreateService(cookiesFile: "/run/secrets/env-cookies.txt");
        await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );
        Assert.True(File.Exists(options.ActiveManagedCookiesFile));

        var result = await service.DeleteAsync(
            CookieProviderIdsConstants.YouTube,
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal("deleted", result.Outcome);
        Assert.Empty(_store.Rows);
        Assert.False(File.Exists(options.ActiveManagedCookiesFile));
        var youtube = result.Status.Providers.Single(item => item.Provider == "youtube");
        Assert.False(youtube.Configured);
        Assert.True(youtube.Active);
        Assert.Equal("environment", youtube.Source);
        Assert.True(youtube.EnvironmentFallbackConfigured);
        Assert.Contains(_activity.Activities, item => item.Action == "cookies-deleted");
    }

    [Fact]
    public async Task RecheckFailureUpdatesOnlyMetadataAndNeverDisablesCookies()
    {
        var (service, options, _) = CreateService();
        await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );
        _probe.Result = new CookieProbeResult(
            CookieProbeOutcome.Rejected,
            "Проверка cookies отклонена."
        );

        var result = await service.VerifyAsync(
            CookieProviderIdsConstants.YouTube,
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Succeeded);
        Assert.Equal("rejected", result.Outcome);
        var row = Assert.Single(_store.Rows);
        Assert.Equal("rejected", row.VerificationStatus);
        Assert.NotNull(row.VerifiedAtUtc);
        Assert.True(File.Exists(options.ActiveManagedCookiesFile));
        var youtube = result.Status.Providers.Single(item => item.Provider == "youtube");
        Assert.True(youtube.Configured);
        Assert.True(youtube.Active);
        Assert.Equal("managed", youtube.Source);
        Assert.Equal("rejected", youtube.VerificationStatus);

        _probe.Result = new CookieProbeResult(
            CookieProbeOutcome.Verified,
            "Cookies проверены через yt-dlp."
        );
        _time.Advance(TimeSpan.FromMinutes(5));
        var verified = await service.VerifyAsync(
            CookieProviderIdsConstants.YouTube,
            TestContext.Current.CancellationToken
        );

        Assert.True(verified.Succeeded);
        Assert.Equal("verified", verified.Outcome);
        var verifiedStatus = verified.Status.Providers.Single(item => item.Provider == "youtube");
        Assert.Equal("verified", verifiedStatus.VerificationStatus);
        Assert.Equal(_time.GetUtcNow(), verifiedStatus.VerifiedAt);
        Assert.True(verifiedStatus.Active);
    }

    [Fact]
    public async Task DecryptionFailureIsReportedUnavailableAndCanBeReplaced()
    {
        var (service, _, _) = CreateService();
        await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );

        var otherProtector = new DataProtectionCookieProtector(
            new EphemeralDataProtectionProvider(),
            NullLogger<DataProtectionCookieProtector>.Instance
        );
        var (brokenService, _, brokenRuntime) = CreateService(protectorOverride: otherProtector);
        await brokenRuntime.RefreshAsync(TestContext.Current.CancellationToken);

        var status = await brokenService.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.True(status.DatabaseAvailable);
        Assert.Null(status.DatabaseMessage);
        var youtube = status.Providers.Single(item => item.Provider == "youtube");
        Assert.True(youtube.Configured);
        Assert.False(youtube.Active);
        Assert.Equal("unavailable", youtube.Source);
        Assert.Equal("unavailable", youtube.VerificationStatus);

        _probe.Result = new CookieProbeResult(
            CookieProbeOutcome.Verified,
            "Cookies проверены через yt-dlp."
        );
        var replaced = await brokenService.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\tnew-value"),
            TestContext.Current.CancellationToken
        );

        Assert.True(replaced.Succeeded, replaced.Message);
        Assert.Equal(2, Assert.Single(_store.Rows).Revision);
    }

    [Fact]
    public async Task ConcurrentUploadsAreSerializedPerProvider()
    {
        _store.SaveDelay = TimeSpan.FromMilliseconds(30);
        var (service, _, _) = CreateService();

        var results = await Task.WhenAll(
            Enumerable
                .Range(0, 4)
                .Select(index =>
                    service.UploadAsync(
                        CookieProviderIdsConstants.YouTube,
                        Stream($".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\tvalue-{index}"),
                        TestContext.Current.CancellationToken
                    )
                )
        );

        Assert.All(results, result => Assert.True(result.Succeeded, result.Message));
        Assert.Equal(1, _store.MaxConcurrentSaves);
        Assert.Equal(4, Assert.Single(_store.Rows).Revision);
    }

    [Fact]
    public async Task StorageFailureReturnsStorageUnavailableWithoutThrowing()
    {
        _store.FailSaves = true;
        var (service, _, _) = CreateService();

        var result = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Succeeded);
        Assert.Equal("storage-unavailable", result.Outcome);
        Assert.False(result.Status.DatabaseAvailable);
    }

    [Fact]
    public async Task SyncAndUploadRecordEventsWithSourceRevisionAndNotify()
    {
        var eventStore = new InMemoryCookieEventStore();
        var notifier = new RecordingCookieNotifier();
        var (service, _, _) = CreateService(eventStore: eventStore, notifier: notifier);
        var ct = TestContext.Current.CancellationToken;

        var synced = await service.SyncAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            loaderVersion: null,
            scriptRevision: null,
            ct
        );
        var uploaded = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\treplaced-value"),
            ct
        );

        Assert.True(synced.Succeeded);
        Assert.True(uploaded.Succeeded);
        var events = eventStore.Events;
        Assert.Equal(2, events.Count);
        var syncEvent = Assert.Single(
            events,
            item => item.Source == "userscript" && item.Action == "sync"
        );
        Assert.Equal("saved", syncEvent.Outcome);
        Assert.Equal("youtube", syncEvent.Provider);
        Assert.Equal(1, syncEvent.Revision);
        Assert.True(syncEvent.DurationMs >= 0);
        var uploadEvent = Assert.Single(
            events,
            item => item.Source == "manual" && item.Action == "upload"
        );
        Assert.Equal("saved", uploadEvent.Outcome);
        Assert.Equal(2, uploadEvent.Revision);
        Assert.Equal(["saved", "saved"], notifier.Calls.Select(item => item.Outcome).ToArray());
    }

    [Fact]
    public async Task VerifyScheduledAndDeleteRecordSourcesAndScheduledSkipsEnvironmentFallback()
    {
        var eventStore = new InMemoryCookieEventStore();
        var notifier = new RecordingCookieNotifier();
        var (service, _, _) = CreateService(eventStore: eventStore, notifier: notifier);
        var ct = TestContext.Current.CancellationToken;
        await service.UploadAsync(CookieProviderIdsConstants.YouTube, Stream(YoutubeCookie), ct);

        var manual = await service.VerifyAsync(CookieProviderIdsConstants.YouTube, ct);
        var scheduled = await service.VerifyScheduledAsync(CookieProviderIdsConstants.YouTube, ct);
        var deleted = await service.DeleteAsync(CookieProviderIdsConstants.YouTube, ct);

        Assert.Equal("verified", manual.Outcome);
        Assert.Equal("verified", scheduled.Outcome);
        Assert.Equal("deleted", deleted.Outcome);
        Assert.Contains(
            eventStore.Events,
            item => item.Source == "manual" && item.Action == "verify" && item.Outcome == "verified"
        );
        Assert.Contains(
            eventStore.Events,
            item =>
                item.Source == "scheduled" && item.Action == "verify" && item.Outcome == "verified"
        );
        Assert.Contains(
            eventStore.Events,
            item => item.Source == "manual" && item.Action == "delete" && item.Outcome == "deleted"
        );
        Assert.Equal(1, notifier.Calls.Count(item => item.Outcome == "saved"));
        Assert.Equal(2, notifier.Calls.Count(item => item.Outcome == "verified"));

        var envEventStore = new InMemoryCookieEventStore();
        var (envService, _, _) = CreateService(
            cookiesFile: Path.Combine(_directory.Root, "env-cookies.txt"),
            eventStore: envEventStore
        );
        var probesBefore = _probe.Calls.Count;
        var envScheduled = await envService.VerifyScheduledAsync(
            CookieProviderIdsConstants.YouTube,
            ct
        );

        Assert.False(envScheduled.Succeeded);
        Assert.Equal("not-configured", envScheduled.Outcome);
        Assert.Equal(probesBefore, _probe.Calls.Count);
        Assert.Contains(
            envEventStore.Events,
            item => item.Source == "scheduled" && item.Action == "verify"
        );
    }

    [Fact]
    public async Task EventStoreAndNotifierFailuresDoNotBreakUpload()
    {
        var eventStore = new InMemoryCookieEventStore { FailAdds = true };
        var notifier = new RecordingCookieNotifier { Throw = true };
        var (service, _, _) = CreateService(eventStore: eventStore, notifier: notifier);

        var result = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal("saved", result.Outcome);
        Assert.Single(notifier.Calls);
        Assert.Equal("saved", notifier.Calls[0].Outcome);
        Assert.Empty(eventStore.Events);
    }

    [Fact]
    public async Task UploadAndDeleteStorageFailureStillRecordEvents()
    {
        _store.FailSaves = true;
        var eventStore = new InMemoryCookieEventStore();
        var (service, _, _) = CreateService(eventStore: eventStore);
        var ct = TestContext.Current.CancellationToken;

        var upload = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            ct
        );
        var delete = await service.DeleteAsync(CookieProviderIdsConstants.YandexMusic, ct);

        Assert.Equal("storage-unavailable", upload.Outcome);
        Assert.Equal("deleted", delete.Outcome);
        Assert.Contains(
            eventStore.Events,
            item =>
                item.Source == "manual"
                && item.Action == "upload"
                && item.Outcome == "storage-unavailable"
                && item.Level == "error"
        );
        Assert.Contains(
            eventStore.Events,
            item => item.Source == "manual" && item.Action == "delete" && item.Outcome == "deleted"
        );
    }

    [Fact]
    public async Task StatusIncludesProbeTargetCountFromSnapshot()
    {
        var probeTargetStore = new InMemoryCookieProbeTargetStore();
        var failedAt = new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero);
        probeTargetStore.Add(
            new CookieProbeTarget(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=one",
                1,
                failedAt,
                failedAt,
                null
            )
        );
        probeTargetStore.Add(
            new CookieProbeTarget(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=two",
                1,
                failedAt,
                failedAt,
                null
            )
        );
        probeTargetStore.Add(
            new CookieProbeTarget(
                CookieProvider.YandexMusic,
                "https://music.yandex.ru/album/1/track/2",
                1,
                failedAt,
                failedAt,
                null
            )
        );
        var (service, _, runtime) = CreateService(probeTargetStore: probeTargetStore);
        await runtime.RefreshAsync(TestContext.Current.CancellationToken);

        var status = await service.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            2,
            status.Providers.Single(item => item.Provider == "youtube").ProbeTargetCount
        );
        Assert.Equal(
            1,
            status.Providers.Single(item => item.Provider == "yandex-music").ProbeTargetCount
        );
    }

    [Fact]
    public async Task SyncSavesStateWithCountsDomainsMatchesAndVersionHeaders()
    {
        var userscriptStates = new InMemoryCookieUserscriptStateStore();
        var probeStates = new InMemoryCookieProbeStateStore();
        var (service, _, _) = CreateService(
            userscriptStateStore: userscriptStates,
            probeStateStore: probeStates
        );
        var ct = TestContext.Current.CancellationToken;

        var saved = await service.SyncAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            "1.1.3",
            7,
            ct
        );

        Assert.True(saved.Succeeded, saved.Message);
        var state = Assert.Single(userscriptStates.Rows);
        Assert.Equal("1.1.3", state.LoaderVersion);
        Assert.Equal(7, state.ScriptRevision);
        Assert.Equal(_time.GetUtcNow(), state.LastSyncAtUtc);
        Assert.Equal("saved", state.LastSyncOutcome);
        Assert.Equal(1, state.LastSyncCookieCount);
        Assert.Equal(["youtube.com"], state.LastSyncDomains);
        Assert.Equal(1, state.LastSyncRevision);
        Assert.Equal(1, state.LastSyncComparedJarRevision);
        Assert.True(state.LastSyncMatchesJar);

        var probeState = Assert.Single(probeStates.Rows);
        Assert.Equal("userscript", probeState.Source);
        Assert.Equal("candidate", probeState.Scope);
        Assert.Equal("verified", probeState.Outcome);
        Assert.Null(probeState.Stage);
        Assert.Null(probeState.FailedTarget);
    }

    [Fact]
    public async Task RejectedSyncCandidateRecordsComparisonWithoutReplacingStoredJar()
    {
        var userscriptStates = new InMemoryCookieUserscriptStateStore();
        var probeStates = new InMemoryCookieProbeStateStore();
        var (service, _, _) = CreateService(
            userscriptStateStore: userscriptStates,
            probeStateStore: probeStates
        );
        var ct = TestContext.Current.CancellationToken;
        await service.SyncAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            null,
            null,
            ct
        );
        _time.Advance(TimeSpan.FromMinutes(1));
        _probe.Result = new CookieProbeResult(
            CookieProbeOutcome.Rejected,
            "Проверка cookies отклонена.",
            CookieProbeStage.Canary,
            "https://www.youtube.com/watch?v=failedTarget"
        );

        var rejected = await service.SyncAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\tnew-value"),
            null,
            null,
            ct
        );

        Assert.False(rejected.Succeeded);
        Assert.Equal("rejected", rejected.Outcome);
        var row = Assert.Single(_store.Rows);
        Assert.Equal(1, row.Revision);
        var state = Assert.Single(userscriptStates.Rows);
        Assert.Equal("rejected", state.LastSyncOutcome);
        Assert.Equal(1, state.LastSyncCookieCount);
        Assert.Equal(["youtube.com"], state.LastSyncDomains);
        Assert.Null(state.LastSyncRevision);
        Assert.Equal(1, state.LastSyncComparedJarRevision);
        Assert.False(state.LastSyncMatchesJar);
        var probe = Assert.Single(probeStates.Rows);
        Assert.Equal("candidate", probe.Scope);
        Assert.Equal("rejected", probe.Outcome);
        Assert.Equal(CookieProbeStage.Canary, probe.Stage);
        Assert.Equal("https://www.youtube.com/watch?v=failedTarget", probe.FailedTarget);
    }

    [Fact]
    public async Task RejectedSyncWithSameCookiesReportsMatch()
    {
        var userscriptStates = new InMemoryCookieUserscriptStateStore();
        var (service, _, _) = CreateService(userscriptStateStore: userscriptStates);
        var ct = TestContext.Current.CancellationToken;
        await service.SyncAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            null,
            null,
            ct
        );
        _probe.Result = new CookieProbeResult(
            CookieProbeOutcome.Rejected,
            "Проверка cookies отклонена."
        );

        await service.SyncAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            null,
            null,
            ct
        );

        Assert.True(Assert.Single(userscriptStates.Rows).LastSyncMatchesJar);
    }

    [Fact]
    public async Task InvalidSyncRecordsInvalidStateAndDoesNotTouchProbeState()
    {
        var userscriptStates = new InMemoryCookieUserscriptStateStore();
        var probeStates = new InMemoryCookieProbeStateStore();
        var (service, _, _) = CreateService(
            userscriptStateStore: userscriptStates,
            probeStateStore: probeStates
        );

        var result = await service.SyncAsync(
            CookieProviderIdsConstants.YouTube,
            Stream("broken line"),
            null,
            null,
            TestContext.Current.CancellationToken
        );

        Assert.Equal("invalid", result.Outcome);
        Assert.Empty(probeStates.Rows);
        var state = Assert.Single(userscriptStates.Rows);
        Assert.Equal("invalid", state.LastSyncOutcome);
        Assert.Null(state.LastSyncCookieCount);
        Assert.Empty(state.LastSyncDomains);
        Assert.Null(state.LastSyncComparedJarRevision);
        Assert.Null(state.LastSyncMatchesJar);
    }

    [Fact]
    public async Task ProbeStateUsesCandidateScopeForUploadAndActiveScopeForVerify()
    {
        var probeStates = new InMemoryCookieProbeStateStore();
        var (service, _, _) = CreateService(probeStateStore: probeStates);
        var ct = TestContext.Current.CancellationToken;

        await service.UploadAsync(CookieProviderIdsConstants.YouTube, Stream(YoutubeCookie), ct);
        Assert.Equal("candidate", Assert.Single(probeStates.Rows).Scope);
        Assert.Equal("manual", Assert.Single(probeStates.Rows).Source);

        _time.Advance(TimeSpan.FromMinutes(1));
        await service.VerifyAsync(CookieProviderIdsConstants.YouTube, ct);
        Assert.Equal("active", Assert.Single(probeStates.Rows).Scope);
        Assert.Equal("manual", Assert.Single(probeStates.Rows).Source);

        _time.Advance(TimeSpan.FromMinutes(1));
        await service.VerifyScheduledAsync(CookieProviderIdsConstants.YouTube, ct);
        Assert.Equal("active", Assert.Single(probeStates.Rows).Scope);
        Assert.Equal("scheduled", Assert.Single(probeStates.Rows).Source);
    }

    [Fact]
    public async Task ProbeStateStoreFailureDoesNotBreakUploadVerifyDelete()
    {
        var probeStates = new InMemoryCookieProbeStateStore { FailWrites = true };
        var userscriptStates = new InMemoryCookieUserscriptStateStore { FailWrites = true };
        var (service, _, _) = CreateService(
            userscriptStateStore: userscriptStates,
            probeStateStore: probeStates
        );
        var ct = TestContext.Current.CancellationToken;

        var uploaded = await service.UploadAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            ct
        );
        var synced = await service.SyncAsync(
            CookieProviderIdsConstants.YouTube,
            Stream(YoutubeCookie),
            "1.1.3",
            0,
            ct
        );
        var verified = await service.VerifyAsync(CookieProviderIdsConstants.YouTube, ct);
        var deleted = await service.DeleteAsync(CookieProviderIdsConstants.YouTube, ct);

        Assert.True(uploaded.Succeeded, uploaded.Message);
        Assert.True(synced.Succeeded, synced.Message);
        Assert.True(verified.Succeeded, verified.Message);
        Assert.True(deleted.Succeeded, deleted.Message);
    }

    private (
        ManagedCookiesService Service,
        YouTubeOptions Options,
        ManagedCookieRuntime Runtime
    ) CreateService(
        string cookiesFile = "",
        ICookiePayloadProtector? protectorOverride = null,
        InMemoryCookieEventStore? eventStore = null,
        RecordingCookieNotifier? notifier = null,
        InMemoryCookieProbeTargetStore? probeTargetStore = null,
        InMemoryCookieUserscriptStateStore? userscriptStateStore = null,
        InMemoryCookieProbeStateStore? probeStateStore = null
    )
    {
        var protector = protectorOverride ?? CreateProtector();
        var options = new YouTubeOptions
        {
            CookiesDirectory = Path.Combine(_directory.Root, "cookies"),
            CookiesFile = cookiesFile,
            CookieProbeTimeoutSeconds = 1,
            CookieProbeMaxConcurrency = 1,
        };
        var runtime = new ManagedCookieRuntime(
            _store,
            protector,
            Microsoft.Extensions.Options.Options.Create(options),
            NullLogger<ManagedCookieRuntime>.Instance,
            probeTargetStore
        );
        var service = new ManagedCookiesService(
            _store,
            protector,
            _probe,
            runtime,
            _activity,
            _time,
            eventStore is null
                ? null
                : new CookieEventRecorder(eventStore, NullLogger<CookieEventRecorder>.Instance),
            notifier,
            NullLogger<ManagedCookiesService>.Instance,
            userscriptStateStore,
            probeStateStore
        );

        return (service, options, runtime);
    }

    private static DataProtectionCookieProtector CreateProtector() =>
        new(SharedProtectionProvider.Value, NullLogger<DataProtectionCookieProtector>.Instance);

    private static MemoryStream Stream(string content) =>
        new(System.Text.Encoding.UTF8.GetBytes(content));

    private sealed class TruncatedBodyStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new BadHttpRequestException("Unexpected end of request content.", 400);

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) =>
            ValueTask.FromException<int>(
                new BadHttpRequestException("Unexpected end of request content.", 400)
            );

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }

    private static readonly Lazy<IDataProtectionProvider> SharedProtectionProvider = new(() =>
        new EphemeralDataProtectionProvider()
    );
}
