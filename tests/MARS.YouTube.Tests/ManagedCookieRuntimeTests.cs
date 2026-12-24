using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Cookies;
using MARS.YouTube.Tests.Fakes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class ManagedCookieRuntimeTests : IDisposable
{
    private static readonly TimeSpan UtcOffset = TimeSpan.Zero;
    private readonly TemporaryDirectory _directory = new();
    private readonly InMemoryManagedCookieStore _store = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void ResolvesEnvironmentWhenNoManagedRowsExist()
    {
        var options = CreateOptions(cookiesFile: "/run/secrets/env-cookies.txt");
        var runtime = CreateRuntime(options);

        var resolution = runtime.Resolve();

        Assert.Equal(CookieSourceKind.Environment, resolution.Kind);
        Assert.Equal("/run/secrets/env-cookies.txt", resolution.CookiesFile);
    }

    [Fact]
    public async Task ManagedWinsOverEnvironmentAndCombinesProvidersAtomically()
    {
        var options = CreateOptions(cookiesFile: "/run/secrets/env-cookies.txt");
        var runtime = CreateRuntime(options);
        await StoreYoutubeAsync("SID", "yt-value");
        await StoreYandexAsync("Session_id", "ya-value");

        await runtime.RefreshAsync(TestContext.Current.CancellationToken);

        var resolution = runtime.Resolve();
        Assert.Equal(CookieSourceKind.Managed, resolution.Kind);
        Assert.Equal(options.ActiveManagedCookiesFile, resolution.CookiesFile);
        Assert.True(File.Exists(options.ActiveManagedCookiesFile));

        var active = await File.ReadAllTextAsync(
            options.ActiveManagedCookiesFile,
            TestContext.Current.CancellationToken
        );
        Assert.Contains("SID", active);
        Assert.Contains("yt-value", active);
        Assert.Contains("Session_id", active);
        Assert.Contains("ya-value", active);
        Assert.DoesNotContain("env-cookies", active);

        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite,
                File.GetUnixFileMode(options.ActiveManagedCookiesFile)
            );
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(options.PrivateCookiesDirectory)
            );
        }

        Assert.DoesNotContain(
            Directory.EnumerateFiles(options.PrivateCookiesDirectory),
            path => path.Contains(".tmp-", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task DeleteAllRowsRemovesActiveFileAndRestoresEnvFallback()
    {
        var options = CreateOptions(cookiesFile: "/run/secrets/env-cookies.txt");
        var runtime = CreateRuntime(options);
        await StoreYoutubeAsync("SID", "yt-value");
        await runtime.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.True(File.Exists(options.ActiveManagedCookiesFile));

        Assert.True(
            await _store.DeleteAsync(
                CookieProviderIdsConstants.YouTube,
                expectedRevision: null,
                TestContext.Current.CancellationToken
            )
        );
        await runtime.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.False(File.Exists(options.ActiveManagedCookiesFile));
        var resolution = runtime.Resolve();
        Assert.Equal(CookieSourceKind.Environment, resolution.Kind);
        Assert.Equal("/run/secrets/env-cookies.txt", resolution.CookiesFile);
    }

    [Fact]
    public async Task DecryptionFailureMakesManagedCookiesUnavailableWithoutUsingEnv()
    {
        var options = CreateOptions(cookiesFile: "/run/secrets/env-cookies.txt");
        var runtime = CreateRuntime(options);
        await StoreYoutubeAsync("SID", "yt-value");
        var row = _store.Rows.Single();
        await _store.SaveAsync(
            new NewManagedCookieJar(
                CookieProvider.YouTube,
                "corrupted-ciphertext",
                row.CookieCount,
                row.Domains,
                row.UpdatedAtUtc,
                row.VerifiedAtUtc,
                row.VerificationStatus,
                row.VerificationMessage
            ),
            TestContext.Current.CancellationToken
        );

        await runtime.RefreshAsync(TestContext.Current.CancellationToken);

        var resolution = runtime.Resolve();
        Assert.Equal(CookieSourceKind.Unavailable, resolution.Kind);
        Assert.Null(resolution.CookiesFile);
        Assert.False(File.Exists(options.ActiveManagedCookiesFile));
        var state = runtime
            .GetSnapshot()
            .Providers.Single(item => item.Provider == CookieProvider.YouTube);
        Assert.True(state.HasManagedJar);
        Assert.False(state.IsDecryptable);
    }

    [Fact]
    public async Task DatabaseUnavailableFallsBackToEnvironmentAndRecovers()
    {
        var options = CreateOptions(cookiesFile: "/run/secrets/env-cookies.txt");
        var runtime = CreateRuntime(options);
        _store.FailLoads = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            runtime.RefreshAsync(TestContext.Current.CancellationToken)
        );
        runtime.MarkDatabaseUnavailable();

        Assert.False(runtime.GetSnapshot().DatabaseAvailable);
        Assert.Equal(CookieSourceKind.Environment, runtime.Resolve().Kind);

        _store.FailLoads = false;
        await StoreYoutubeAsync("SID", "yt-value");
        await runtime.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.True(runtime.GetSnapshot().DatabaseAvailable);
        Assert.Equal(CookieSourceKind.Managed, runtime.Resolve().Kind);
    }

    [Fact]
    public async Task ConcurrentRefreshCallsDoNotCorruptActiveFile()
    {
        var options = CreateOptions(cookiesFile: string.Empty);
        var runtime = CreateRuntime(options);
        await StoreYoutubeAsync("SID", "yt-value");

        await Task.WhenAll(
            Enumerable
                .Range(0, 8)
                .Select(_ => runtime.RefreshAsync(TestContext.Current.CancellationToken))
        );

        Assert.True(File.Exists(options.ActiveManagedCookiesFile));
        var content = await File.ReadAllTextAsync(
            options.ActiveManagedCookiesFile,
            TestContext.Current.CancellationToken
        );
        Assert.Contains("SID", content);
    }

    private async Task StoreYoutubeAsync(string name, string value)
    {
        var result = NetscapeCookieJar.ParseAndFilter(
            $".youtube.com\tTRUE\t/\tTRUE\t1893456000\t{name}\t{value}",
            CookieProvider.YouTube
        );
        var protector = CreateProtector();
        await _store.SaveAsync(
            new NewManagedCookieJar(
                CookieProvider.YouTube,
                protector.Protect(CookieProvider.YouTube, NetscapeCookieJar.Format(result.Cookies)),
                result.Cookies.Count,
                NetscapeCookieJar.GetDomainSummary(result.Cookies),
                new DateTimeOffset(2026, 1, 1, 0, 0, 0, UtcOffset),
                new DateTimeOffset(2026, 1, 1, 0, 0, 0, UtcOffset),
                "verified",
                "ok"
            ),
            TestContext.Current.CancellationToken
        );
    }

    private async Task StoreYandexAsync(string name, string value)
    {
        var result = NetscapeCookieJar.ParseAndFilter(
            $".yandex.ru\tTRUE\t/\tTRUE\t1893456000\t{name}\t{value}",
            CookieProvider.YandexMusic
        );
        var protector = CreateProtector();
        await _store.SaveAsync(
            new NewManagedCookieJar(
                CookieProvider.YandexMusic,
                protector.Protect(
                    CookieProvider.YandexMusic,
                    NetscapeCookieJar.Format(result.Cookies)
                ),
                result.Cookies.Count,
                NetscapeCookieJar.GetDomainSummary(result.Cookies),
                new DateTimeOffset(2026, 1, 1, 0, 0, 0, UtcOffset),
                new DateTimeOffset(2026, 1, 1, 0, 0, 0, UtcOffset),
                "verified",
                "ok"
            ),
            TestContext.Current.CancellationToken
        );
    }

    private YouTubeOptions CreateOptions(string cookiesFile) =>
        new()
        {
            CookiesDirectory = Path.Combine(_directory.Root, "cookies"),
            CookiesFile = cookiesFile,
        };

    private static DataProtectionCookieProtector CreateProtector() =>
        new(SharedProtectionProvider.Value, NullLogger<DataProtectionCookieProtector>.Instance);

    [Fact]
    public async Task RefreshLoadsProbeTargetCountsPerProvider()
    {
        var store = new InMemoryCookieProbeTargetStore();
        var failedAt = new DateTimeOffset(2026, 2, 1, 10, 0, 0, UtcOffset);
        store.Add(
            new CookieProbeTarget(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=one",
                1,
                failedAt,
                failedAt,
                null
            )
        );
        store.Add(
            new CookieProbeTarget(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=two",
                2,
                failedAt,
                failedAt,
                null
            )
        );
        store.Add(
            new CookieProbeTarget(
                CookieProvider.YandexMusic,
                "https://music.yandex.ru/album/1/track/2",
                1,
                failedAt,
                failedAt,
                null
            )
        );
        var runtime = CreateRuntime(CreateOptions(string.Empty), store);

        await runtime.RefreshAsync(TestContext.Current.CancellationToken);

        var snapshot = runtime.GetSnapshot();
        Assert.Equal(2, snapshot.ProbeTargetCounts[CookieProvider.YouTube]);
        Assert.Equal(1, snapshot.ProbeTargetCounts[CookieProvider.YandexMusic]);
    }

    [Fact]
    public async Task ProbeTargetCountFailureDoesNotBreakRefresh()
    {
        var options = CreateOptions(cookiesFile: string.Empty);
        var targetStore = new InMemoryCookieProbeTargetStore { FailCounts = true };
        var runtime = CreateRuntime(options, targetStore);
        await StoreYoutubeAsync("SID", "yt-value");

        await runtime.RefreshAsync(TestContext.Current.CancellationToken);

        var snapshot = runtime.GetSnapshot();
        Assert.True(snapshot.DatabaseAvailable);
        Assert.Equal(CookieSourceKind.Managed, runtime.Resolve().Kind);
        Assert.Equal(0, snapshot.ProbeTargetCounts[CookieProvider.YouTube]);
        Assert.Equal(0, snapshot.ProbeTargetCounts[CookieProvider.YandexMusic]);
    }

    private ManagedCookieRuntime CreateRuntime(
        YouTubeOptions options,
        ICookieProbeTargetStore? probeTargetStore = null
    ) =>
        new(
            _store,
            CreateProtector(),
            Microsoft.Extensions.Options.Options.Create(options),
            NullLogger<ManagedCookieRuntime>.Instance,
            probeTargetStore
        );

    private static readonly Lazy<IDataProtectionProvider> SharedProtectionProvider = new(() =>
        new EphemeralDataProtectionProvider()
    );
}
