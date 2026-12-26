using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class CookieHealthServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _time = new(Now);
    private readonly InMemoryCookieUserscriptStateStore _userscriptStates = new();
    private readonly InMemoryCookieProbeStateStore _probeStates = new();
    private readonly InMemoryCookieProbeTargetStore _targets = new();
    private readonly InMemoryCookieUserscriptStore _userscriptStore = new();

    [Fact]
    public async Task FreshManagedVerifiedCookiesReturnOk()
    {
        var service = Create(
            managedState: ManagedState(updatedAt: Now.AddHours(-1), verifiedAt: Now.AddHours(-1))
        );

        var health = await service.GetHealthAsync(TestContext.Current.CancellationToken);

        Assert.True(health.DatabaseAvailable);
        Assert.Equal(2, health.Providers.Length);
        var youtube = Provider(health, "youtube");
        Assert.Equal("ok", youtube.Verdict);
        Assert.Contains("Работает", youtube.Summary, StringComparison.Ordinal);
        Assert.Null(youtube.ActionHint);
        Assert.True(youtube.Backend.Configured);
        Assert.True(youtube.Backend.Active);
        Assert.Equal("managed", youtube.Backend.Source);
        Assert.Equal("youtube.com", Assert.Single(youtube.Backend.Domains));
        Assert.False(youtube.Userscript.LoaderOutdated);
        Assert.Equal(
            UserscriptTemplateConstants.LoaderVersion,
            youtube.Userscript.LatestLoaderVersion
        );
        Assert.False(youtube.Userscript.IsOnline);
        Assert.Null(youtube.Userscript.Capabilities);
        Assert.False(youtube.Userscript.SyncRequestPending);
        Assert.False(youtube.Userscript.PingPending);
        Assert.Null(youtube.LastSync);
        Assert.Null(youtube.Probe.ProbedAtUtc);
        Assert.Equal(0, youtube.Tracks.TotalCount);
        Assert.Empty(youtube.Tracks.Items);
    }

    [Fact]
    public async Task RejectedVerificationReturnsRejected()
    {
        var service = Create(
            managedState: ManagedState(
                verificationStatus: "rejected",
                verificationMessage: "Проверка cookies отклонена."
            )
        );

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("rejected", youtube.Verdict);
        Assert.Contains("Cookies отклонены", youtube.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnavailableVerificationReturnsVerificationUnavailable()
    {
        var service = Create(managedState: ManagedState(verificationStatus: "unavailable"));

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("verification_unavailable", youtube.Verdict);
        Assert.Contains("Проверка недоступна", youtube.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UndecryptableManagedJarReturnsUnavailable()
    {
        var service = Create(managedState: ManagedState(decryptable: false));

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("unavailable", youtube.Verdict);
        Assert.Contains("Cookies недоступны", youtube.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoManagedAndNoFallbackReturnsNotConfigured()
    {
        var service = Create(managedState: null, hasManagedRows: false, envFallback: false);

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("not_configured", youtube.Verdict);
        Assert.Contains("Не настроено", youtube.Summary, StringComparison.Ordinal);
        Assert.NotNull(youtube.ActionHint);
    }

    [Fact]
    public async Task EnvironmentFallbackIsNeutralEvenWithoutManualVerification()
    {
        var service = Create(managedState: null, hasManagedRows: false, envFallback: true);

        var health = await service.GetHealthAsync(TestContext.Current.CancellationToken);
        foreach (var provider in new[] { "youtube", "yandex-music" })
        {
            var item = Provider(health, provider);
            Assert.Equal("environment_fallback", item.Verdict);
            Assert.Contains("Резервный файл", item.Summary, StringComparison.Ordinal);
            Assert.Null(item.ActionHint);
            Assert.Equal("environment", item.Backend.Source);
            Assert.True(item.Backend.Active);
            Assert.False(item.Backend.Configured);
            Assert.True(item.Backend.EnvironmentFallbackConfigured);
        }
    }

    [Fact]
    public async Task ManagedRowsForOneProviderSuppressEnvironmentFallbackForOtherProvider()
    {
        var service = Create(managedState: ManagedState(), hasManagedRows: true, envFallback: true);

        var health = await service.GetHealthAsync(TestContext.Current.CancellationToken);
        var youtube = Provider(health, "youtube");
        var yandex = Provider(health, "yandex-music");

        Assert.Equal("ok", youtube.Verdict);
        Assert.Equal("managed", youtube.Backend.Source);
        Assert.True(youtube.Backend.Active);

        Assert.Equal("not_configured", yandex.Verdict);
        Assert.Contains("Не настроено", yandex.Summary, StringComparison.Ordinal);
        Assert.Equal("none", yandex.Backend.Source);
        Assert.False(yandex.Backend.Active);
        Assert.False(yandex.Backend.Configured);
    }

    [Fact]
    public async Task FreshRejectedSyncCandidateReturnsRejectedAndSaysStoredSetNotUpdated()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddMinutes(-5),
                LastSyncOutcome = "rejected",
                LastSyncMessage = "Проверка cookies отклонена.",
                LastSyncCookieCount = 1,
                LastSyncDomains = ["youtube.com"],
                LastSyncComparedJarRevision = 1,
                LastSyncMatchesJar = false,
            }
        );
        var service = Create(managedState: ManagedState());

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("rejected", youtube.Verdict);
        Assert.Contains(
            "Сохранённый набор cookies не обновлён",
            youtube.Summary,
            StringComparison.Ordinal
        );
        Assert.Equal("rejected", youtube.LastSync!.Outcome);
        Assert.False(youtube.LastSync.MatchesStoredJar);
    }

    [Fact]
    public async Task FreshUnavailableSyncCandidateReturnsVerificationUnavailableWithoutClaimingSavedInvalid()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddMinutes(-5),
                LastSyncOutcome = "verification-unavailable",
                LastSyncMessage = "Проверка cookies не завершилась за отведённое время.",
            }
        );
        var service = Create(managedState: ManagedState());

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("verification_unavailable", youtube.Verdict);
        Assert.Contains(
            "Сохранённый набор cookies не обновлён",
            youtube.Summary,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("Cookies отклонены", youtube.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OlderFailedSyncIsOverriddenByNewerSuccessfulManualVerify()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddHours(-2),
                LastSyncOutcome = "rejected",
                LastSyncMessage = "Проверка cookies отклонена.",
            }
        );
        var service = Create(
            managedState: ManagedState(updatedAt: Now.AddDays(-2), verifiedAt: Now.AddMinutes(-10))
        );

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("ok", youtube.Verdict);
    }

    [Fact]
    public async Task OlderFailedSyncIsOverriddenByNewerManualUpload()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddHours(-2),
                LastSyncOutcome = "verification-unavailable",
                LastSyncMessage = "Проверка недоступна.",
            }
        );
        var service = Create(
            managedState: ManagedState(
                updatedAt: Now.AddMinutes(-10),
                verifiedAt: Now.AddMinutes(-10)
            )
        );

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("ok", youtube.Verdict);
    }

    [Fact]
    public async Task RejectedManagedJarTakesPriorityOverUnavailableSyncCandidate()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddMinutes(-1),
                LastSyncOutcome = "verification-unavailable",
            }
        );
        var service = Create(managedState: ManagedState(verificationStatus: "rejected"));

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("rejected", youtube.Verdict);
    }

    [Fact]
    public async Task FreshInvalidSyncReturnsAttention()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddMinutes(-5),
                LastSyncOutcome = "invalid",
                LastSyncMessage = "Файл cookies некорректен.",
            }
        );
        var service = Create(managedState: ManagedState());

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("attention", youtube.Verdict);
        Assert.Contains("Требует внимания", youtube.Summary, StringComparison.Ordinal);
        Assert.Contains("синхронизац", youtube.Summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FreshMismatchWithStoredJarReturnsAttention()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddMinutes(-5),
                LastSyncOutcome = "saved",
                LastSyncMatchesJar = false,
            }
        );
        var service = Create(managedState: ManagedState());

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("attention", youtube.Verdict);
        Assert.Contains("отличаются", youtube.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutdatedLoaderAndScriptRevisionMismatchReturnAttention()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSeenAtUtc = Now.AddMinutes(-5),
                LastSeenKind = "heartbeat",
                LoaderVersion = "1.1.2",
                ScriptRevision = 3,
                LastClientLogAtUtc = null,
            }
        );
        await _userscriptStore.CreateAsync(
            "body",
            4,
            Now.AddDays(-1),
            false,
            10,
            TestContext.Current.CancellationToken
        );
        var service = Create(managedState: ManagedState());

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("attention", youtube.Verdict);
        Assert.True(youtube.Userscript.LoaderOutdated);
        Assert.Equal(3, youtube.Userscript.ScriptRevision);
        Assert.Equal(1, youtube.Userscript.ActiveScriptRevision);
        Assert.Equal(
            $"Требует внимания: userscript устарел (версия userscript 1.1.2 вместо {UserscriptTemplateConstants.LoaderVersion}; ревизия скрипта 3 вместо 1).",
            youtube.Summary
        );
        Assert.Equal(
            "Обновите userscript в Tampermonkey/Violentmonkey (автообновление по @updateURL или вручную со страницы /media-cookies), чтобы загрузить актуальную версию.",
            youtube.ActionHint
        );
    }

    [Fact]
    public async Task ClientLogErrorReturnsAttention()
    {
        _userscriptStates.Seed(
            new CookieUserscriptState(
                CookieProvider.YouTube,
                Now.AddMinutes(-2),
                "gm-cookie-unavailable",
                UserscriptTemplateConstants.LoaderVersion,
                0,
                Now.AddMinutes(-2),
                "error",
                "gm-cookie-unavailable",
                "GM_cookie недоступен",
                null,
                null,
                null,
                null,
                [],
                null,
                null,
                null
            )
        );
        var service = Create(managedState: ManagedState());

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("attention", youtube.Verdict);
        Assert.Equal("error", youtube.Userscript.LastClientLog!.Level);
        Assert.Contains("ошибке", youtube.Summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OldJarAndOldVerificationReturnAttentionWithCorrectBoundaries()
    {
        var exactlyFresh = Create(
            managedState: ManagedState(updatedAt: Now.AddDays(-7), verifiedAt: Now.AddHours(-24))
        );
        var freshYoutube = Provider(
            await exactlyFresh.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.Equal("ok", freshYoutube.Verdict);

        var oldService = Create(
            managedState: ManagedState(
                updatedAt: Now.AddDays(-7).AddSeconds(-1),
                verifiedAt: Now.AddDays(-1)
            )
        );
        var oldYoutube = Provider(
            await oldService.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.Equal("attention", oldYoutube.Verdict);
        Assert.Contains("7 дней", oldYoutube.Summary, StringComparison.Ordinal);

        var staleVerificationService = Create(
            managedState: ManagedState(
                updatedAt: Now.AddMinutes(-10),
                verifiedAt: Now.AddHours(-24).AddSeconds(-1)
            )
        );
        var staleYoutube = Provider(
            await staleVerificationService.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.Equal("attention", staleYoutube.Verdict);
        Assert.Contains("24 часов", staleYoutube.Summary, StringComparison.Ordinal);

        var neverVerifiedService = Create(
            managedState: ManagedState(
                updatedAt: Now.AddMinutes(-10),
                verificationStatus: "never"
            ) with
            {
                VerifiedAtUtc = null,
            }
        );
        var neverYoutube = Provider(
            await neverVerifiedService.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.Equal("attention", neverYoutube.Verdict);
        Assert.Contains("не проверялись", neverYoutube.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AttentionReasonsFollowPriorityOrder()
    {
        _userscriptStates.Seed(
            new CookieUserscriptState(
                CookieProvider.YouTube,
                Now.AddMinutes(-5),
                "heartbeat",
                "1.1.0",
                0,
                Now.AddMinutes(-5),
                "error",
                "runtime-exec-failed",
                "boom",
                Now.AddMinutes(-5),
                "invalid",
                "Файл cookies некорректен.",
                0,
                [],
                null,
                null,
                null
            )
        );
        var service = Create(
            managedState: ManagedState(updatedAt: Now.AddDays(-10), verifiedAt: Now.AddDays(-3))
        );

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("attention", youtube.Verdict);
        Assert.Contains("синхронизац", youtube.Summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OnlineBoundaryIsFifteenMinutes()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSeenAtUtc = Now.AddMinutes(-15),
                LoaderVersion = UserscriptTemplateConstants.LoaderVersion,
            }
        );
        var service = Create(managedState: ManagedState());
        var onBoundary = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.True(onBoundary.Userscript.IsOnline);

        _time.Advance(TimeSpan.FromSeconds(1));
        var pastBoundary = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.False(pastBoundary.Userscript.IsOnline);
    }

    [Fact]
    public async Task DatabaseUnavailableReturnsPartialDataAndNeverOk()
    {
        var service = Create(
            managedState: ManagedState(),
            databaseAvailable: false,
            databaseMessage: "БД недоступна."
        );

        var health = await service.GetHealthAsync(TestContext.Current.CancellationToken);

        Assert.False(health.DatabaseAvailable);
        Assert.Equal("БД недоступна.", health.DatabaseMessage);
        var youtube = Provider(health, "youtube");
        Assert.NotEqual("ok", youtube.Verdict);
        Assert.Equal("attention", youtube.Verdict);
        Assert.True(youtube.Backend.Configured);

        var noFallback = Create(
            managedState: null,
            hasManagedRows: false,
            envFallback: false,
            databaseAvailable: false
        );
        var unavailable = Provider(
            await noFallback.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.Equal("unavailable", unavailable.Verdict);
        Assert.NotEqual("ok", unavailable.Verdict);
    }

    [Fact]
    public async Task StoreFailureMarksDatabaseUnavailableAndReturnsPartialState()
    {
        _userscriptStates.FailReads = true;
        _probeStates.FailReads = true;
        _targets.FailReads = true;
        var service = Create(managedState: ManagedState());

        var health = await service.GetHealthAsync(TestContext.Current.CancellationToken);

        Assert.False(health.DatabaseAvailable);
        Assert.NotNull(health.DatabaseMessage);
        var youtube = Provider(health, "youtube");
        Assert.NotEqual("ok", youtube.Verdict);
        Assert.Null(youtube.LastSync);
        Assert.Null(youtube.Userscript.ActiveScriptRevision);
        Assert.True(youtube.Backend.Configured);
    }

    [Fact]
    public async Task ProbeAndLastSyncMapSafelyFormattedFields()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddMinutes(-20),
                LastSyncOutcome = "saved",
                LastSyncMessage = "Cookies проверены и сохранены.",
                LastSyncCookieCount = 3,
                LastSyncDomains = ["youtube.com", "google.com"],
                LastSyncRevision = 2,
                LastSyncComparedJarRevision = 1,
                LastSyncMatchesJar = true,
            }
        );
        _probeStates.Seed(
            new CookieProbeState(
                CookieProvider.YouTube,
                Now.AddMinutes(-10),
                "userscript",
                "candidate",
                "rejected",
                CookieProbeStage.Canary,
                "https://user:pass@www.youtube.com/watch?v=dQw4w9WgXcQ&secret=1",
                "Проверка cookies отклонена."
            )
        );
        var service = Create(
            managedState: ManagedState(
                updatedAt: Now.AddMinutes(-25),
                verifiedAt: Now.AddMinutes(-25)
            )
        );

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("userscript", youtube.Probe.Source);
        Assert.Equal("candidate", youtube.Probe.Scope);
        Assert.Equal("rejected", youtube.Probe.Outcome);
        Assert.Equal("canary", youtube.Probe.Stage);
        Assert.Equal("www.youtube.com/watch", youtube.Probe.FailedTarget!.Label);
        Assert.Equal(
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            youtube.Probe.FailedTarget.SafeUrl
        );
        Assert.DoesNotContain("secret", youtube.Probe.FailedTarget.Label);
        Assert.Equal("saved", youtube.LastSync!.Outcome);
        Assert.Equal(2, youtube.LastSync.Revision);
        Assert.True(youtube.LastSync.MatchesStoredJar);
        Assert.Equal(3, youtube.LastSync.CookieCount);
        Assert.Equal(["youtube.com", "google.com"], youtube.LastSync.Domains);
    }

    [Fact]
    public async Task MatchesStoredJarBecomesNullAfterJarRevisionChanges()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddMinutes(-5),
                LastSyncOutcome = "saved",
                LastSyncComparedJarRevision = 1,
                LastSyncMatchesJar = true,
            }
        );
        var service = Create(managedState: ManagedState() with { Revision = 2 });

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.Null(youtube.LastSync!.MatchesStoredJar);

        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSyncAtUtc = Now.AddMinutes(-5),
                LastSyncOutcome = "saved",
                LastSyncComparedJarRevision = 1,
                LastSyncMatchesJar = true,
            }
        );
        var matchingService = Create(managedState: ManagedState() with { Revision = 1 });
        var matching = Provider(
            await matchingService.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.True(matching.LastSync!.MatchesStoredJar);
    }

    [Fact]
    public async Task TracksSortFailingFirstThenByFailureFreshnessAndLimitToFive()
    {
        var start = Now.AddHours(-3);

        for (var index = 1; index <= 7; index++)
        {
            _targets.Add(
                new CookieProbeTarget(
                    CookieProvider.YouTube,
                    $"https://www.youtube.com/watch?v=video{index:D5}",
                    7 - index,
                    start.AddMinutes(index),
                    start.AddMinutes(index),
                    null
                )
            );
        }

        _targets.Add(
            new CookieProbeTarget(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=rejectedOld",
                1,
                start,
                start,
                Now.AddHours(-2),
                CookieProbeOutcome.Rejected,
                "Отказ 1"
            )
        );
        _targets.Add(
            new CookieProbeTarget(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=rejectedNew",
                1,
                start,
                start,
                Now.AddMinutes(-30),
                CookieProbeOutcome.Rejected,
                "Отказ 2"
            )
        );
        _targets.Add(
            new CookieProbeTarget(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=unavailableNew",
                1,
                start,
                start,
                Now.AddMinutes(-10),
                CookieProbeOutcome.Unavailable,
                "Недоступно"
            )
        );
        var service = Create(managedState: ManagedState());

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal(10, youtube.Tracks.TotalCount);
        Assert.Equal(5, youtube.Tracks.Items.Count);
        Assert.Equal("Недоступно", youtube.Tracks.Items[0].LastError);
        Assert.Equal("unavailable", youtube.Tracks.Items[0].LastOutcome);
        Assert.Equal("Отказ 2", youtube.Tracks.Items[1].LastError);
        Assert.Equal("Отказ 1", youtube.Tracks.Items[2].LastError);

        var rest = youtube.Tracks.Items.Skip(3).ToList();
        Assert.All(rest, item => Assert.Null(item.LastOutcome));
        Assert.True(rest[0].LastFailedAtUtc > rest[1].LastFailedAtUtc);
    }

    [Fact]
    public async Task CapabilitiesAreListedInCanonicalOrderWhenReported()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSeenAtUtc = Now.AddMinutes(-1),
                LastSeenKind = "heartbeat",
                LoaderVersion = UserscriptTemplateConstants.LoaderVersion,
                Capabilities =
                [
                    UserscriptCapabilityConstants.GmCookie,
                    UserscriptCapabilityConstants.GmXmlHttpRequest,
                    UserscriptCapabilityConstants.GmGetValue,
                    UserscriptCapabilityConstants.GmSetValue,
                    UserscriptCapabilityConstants.UnsafeWindow,
                ],
                CapabilitiesUpdatedAtUtc = Now.AddMinutes(-1),
            }
        );
        var service = Create(managedState: ManagedState());

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("ok", youtube.Verdict);
        Assert.NotNull(youtube.Userscript.Capabilities);
        Assert.Equal(
            UserscriptCapabilityConstants.All,
            youtube.Userscript.Capabilities!.Select(item => item.Key)
        );
        Assert.True(
            youtube
                .Userscript.Capabilities!.Single(item =>
                    item.Key == UserscriptCapabilityConstants.GmCookie
                )
                .Available
        );
        Assert.True(
            youtube
                .Userscript.Capabilities!.Single(item =>
                    item.Key == UserscriptCapabilityConstants.UnsafeWindow
                )
                .Available
        );
        Assert.False(
            youtube
                .Userscript.Capabilities!.Single(item =>
                    item.Key == UserscriptCapabilityConstants.GmNotification
                )
                .Available
        );
        Assert.False(
            youtube
                .Userscript.Capabilities!.Single(item =>
                    item.Key == UserscriptCapabilityConstants.GmRegisterMenuCommand
                )
                .Available
        );
    }

    [Fact]
    public async Task MissingRequiredCapabilitiesReturnAttentionVerdict()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSeenAtUtc = Now.AddMinutes(-1),
                LastSeenKind = "heartbeat",
                LoaderVersion = UserscriptTemplateConstants.LoaderVersion,
                Capabilities =
                [
                    UserscriptCapabilityConstants.GmCookie,
                    UserscriptCapabilityConstants.GmXmlHttpRequest,
                ],
                CapabilitiesUpdatedAtUtc = Now.AddMinutes(-1),
            }
        );
        var service = Create(managedState: ManagedState());

        var youtube = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );

        Assert.Equal("capabilities-missing", youtube.Verdict);
        Assert.Contains(
            "Userscript не получил нужные права",
            youtube.Summary,
            StringComparison.Ordinal
        );
        Assert.Contains(
            UserscriptCapabilityConstants.GmGetValue,
            youtube.Summary,
            StringComparison.Ordinal
        );
        Assert.Contains(
            UserscriptCapabilityConstants.GmSetValue,
            youtube.Summary,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "Переустановите или обновите userscript",
            youtube.ActionHint!,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task PendingRequestFlagsCompareRequestTimeWithLastCompletion()
    {
        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSeenAtUtc = Now.AddMinutes(-5),
                LastSeenKind = "heartbeat",
                LoaderVersion = UserscriptTemplateConstants.LoaderVersion,
                LastSyncAtUtc = Now.AddMinutes(-10),
                LastSyncOutcome = "saved",
                SyncRequestedAtUtc = Now.AddMinutes(-4),
                PingRequestedAtUtc = Now.AddMinutes(-4),
            }
        );
        var service = Create(managedState: ManagedState());

        var pending = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.True(pending.Userscript.SyncRequestPending);
        Assert.True(pending.Userscript.PingPending);

        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSeenAtUtc = Now.AddMinutes(-3),
                LastSeenKind = "heartbeat",
                LoaderVersion = UserscriptTemplateConstants.LoaderVersion,
                LastSyncAtUtc = Now.AddMinutes(-3),
                LastSyncOutcome = "saved",
                SyncRequestedAtUtc = Now.AddMinutes(-4),
                PingRequestedAtUtc = Now.AddMinutes(-4),
            }
        );
        var completed = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.False(completed.Userscript.SyncRequestPending);
        Assert.False(completed.Userscript.PingPending);

        _userscriptStates.Seed(
            CookieUserscriptState.Empty(CookieProvider.YouTube) with
            {
                LastSeenAtUtc = Now.AddMinutes(-5),
                LastSeenKind = "heartbeat",
                LoaderVersion = UserscriptTemplateConstants.LoaderVersion,
                LastSyncAtUtc = Now.AddMinutes(-5),
                LastSyncOutcome = "saved",
                SyncRequestedAtUtc = Now.AddMinutes(-5),
                PingRequestedAtUtc = Now.AddMinutes(-5),
            }
        );
        var equal = Provider(
            await service.GetHealthAsync(TestContext.Current.CancellationToken),
            "youtube"
        );
        Assert.False(equal.Userscript.SyncRequestPending);
        Assert.False(equal.Userscript.PingPending);
    }

    private CookieHealthService Create(
        ManagedCookieProviderState? managedState,
        bool hasManagedRows = true,
        bool envFallback = false,
        bool databaseAvailable = true,
        string? databaseMessage = null,
        CookieProvider provider = CookieProvider.YouTube
    )
    {
        var states = Enum.GetValues<CookieProvider>()
            .Select(item =>
                item == provider && managedState is not null
                    ? managedState
                    : ManagedCookieProviderState.Empty(item)
            )
            .ToList();
        var snapshot = new ManagedCookiesSnapshot(
            databaseAvailable,
            databaseMessage,
            states,
            hasManagedRows,
            managedState is not null,
            managedState is not null || envFallback,
            envFallback,
            envFallback ? "/run/secrets/cookies.txt" : null,
            Enum.GetValues<CookieProvider>().ToDictionary(item => item, _ => 0)
        );

        return new CookieHealthService(
            new StubManagedCookieRuntime(snapshot),
            _userscriptStates,
            _probeStates,
            _targets,
            _userscriptStore,
            _time,
            NullLogger<CookieHealthService>.Instance
        );
    }

    private ManagedCookieProviderState ManagedState(
        bool decryptable = true,
        DateTimeOffset? updatedAt = null,
        DateTimeOffset? verifiedAt = null,
        string verificationStatus = "verified",
        string? verificationMessage = null
    ) =>
        new(
            CookieProvider.YouTube,
            true,
            decryptable,
            1,
            2,
            ["youtube.com"],
            updatedAt ?? Now.AddHours(-1),
            verifiedAt ?? Now.AddHours(-1),
            verificationStatus,
            verificationMessage
        );

    private static CookieProviderHealthDto Provider(CookieHealthDto health, string provider) =>
        health.Providers.Single(item => item.Provider == provider);

    private sealed class StubManagedCookieRuntime(ManagedCookiesSnapshot snapshot)
        : IManagedCookieRuntime
    {
        public ManagedCookiesSnapshot GetSnapshot() => snapshot;

        public CookieSourceResolution Resolve() => new(CookieSourceKind.None, null);

        public Task RefreshAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void MarkDatabaseUnavailable() { }
    }
}
