using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Cookies;
using MARS.YouTube.Tests.Fakes;
using Microsoft.AspNetCore.DataProtection;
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
            CookieProviderIds.YouTube,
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
            CookieProviderIds.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );

        var result = await service.UploadAsync(
            CookieProviderIds.YouTube,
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
            CookieProviderIds.YouTube,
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
            CookieProviderIds.YouTube,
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
            CookieProviderIds.YouTube,
            Stream("broken line"),
            TestContext.Current.CancellationToken
        );
        var foreign = await service.UploadAsync(
            CookieProviderIds.YouTube,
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
    public async Task DeleteRestoresEnvironmentFallback()
    {
        var (service, options, _) = CreateService(cookiesFile: "/run/secrets/env-cookies.txt");
        await service.UploadAsync(
            CookieProviderIds.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );
        Assert.True(File.Exists(options.ActiveManagedCookiesFile));

        var result = await service.DeleteAsync(
            CookieProviderIds.YouTube,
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
            CookieProviderIds.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );
        _probe.Result = new CookieProbeResult(
            CookieProbeOutcome.Rejected,
            "Проверка cookies отклонена."
        );

        var result = await service.VerifyAsync(
            CookieProviderIds.YouTube,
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
            CookieProviderIds.YouTube,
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
            CookieProviderIds.YouTube,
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
            CookieProviderIds.YouTube,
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
                        CookieProviderIds.YouTube,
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
            CookieProviderIds.YouTube,
            Stream(YoutubeCookie),
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Succeeded);
        Assert.Equal("storage-unavailable", result.Outcome);
        Assert.False(result.Status.DatabaseAvailable);
    }

    private (
        ManagedCookiesService Service,
        YouTubeOptions Options,
        ManagedCookieRuntime Runtime
    ) CreateService(string cookiesFile = "", ICookiePayloadProtector? protectorOverride = null)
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
            NullLogger<ManagedCookieRuntime>.Instance
        );
        var service = new ManagedCookiesService(
            _store,
            protector,
            _probe,
            runtime,
            _activity,
            _time
        );

        return (service, options, runtime);
    }

    private static DataProtectionCookieProtector CreateProtector() =>
        new(SharedProtectionProvider.Value, NullLogger<DataProtectionCookieProtector>.Instance);

    private static MemoryStream Stream(string content) =>
        new(System.Text.Encoding.UTF8.GetBytes(content));

    private static readonly Lazy<IDataProtectionProvider> SharedProtectionProvider = new(() =>
        new EphemeralDataProtectionProvider()
    );
}
