using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.YouTube.Tests;

public class CookieProbeTargetRecorderTests
{
    private readonly InMemoryCookieProbeTargetStore _store = new();
    private readonly StubRuntime _runtime = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero)
    );

    [Fact]
    public async Task RecordsTargetWhenManagedCookiesAreActive()
    {
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        var recorder = CreateRecorder();

        await recorder.RecordFailureAsync(
            CookieProvider.YouTube,
            "https://www.youtube.com/watch?v=i9lYwVm1NDg",
            TestContext.Current.CancellationToken
        );

        var recorded = Assert.Single(_store.Recorded);
        Assert.Equal(CookieProvider.YouTube, recorded.Provider);
        Assert.Equal("https://www.youtube.com/watch?v=i9lYwVm1NDg", recorded.Target);
        Assert.Equal(_time.GetUtcNow(), recorded.FailedAtUtc);
    }

    [Theory]
    [InlineData(CookieProvider.YouTube)]
    [InlineData(CookieProvider.YandexMusic)]
    public async Task EnvironmentFallbackCountsAsActiveCookies(CookieProvider provider)
    {
        _runtime.Snapshot = Snapshot(environmentFallback: true);
        var recorder = CreateRecorder();

        await recorder.RecordFailureAsync(
            provider,
            "https://music.yandex.ru/album/1/track/2",
            TestContext.Current.CancellationToken
        );

        var recorded = Assert.Single(_store.Recorded);
        Assert.Equal(provider, recorded.Provider);
    }

    [Fact]
    public async Task DoesNotRecordWithoutActiveCookies()
    {
        var recorder = CreateRecorder();
        var inactiveSnapshots = new[]
        {
            Snapshot(),
            Snapshot(managedProvider: CookieProvider.YouTube, activeFileReady: false),
            Snapshot(managedProvider: CookieProvider.YouTube, decryptable: false),
        };

        foreach (var snapshot in inactiveSnapshots)
        {
            _runtime.Snapshot = snapshot;

            await recorder.RecordFailureAsync(
                CookieProvider.YouTube,
                "https://www.youtube.com/watch?v=i9lYwVm1NDg",
                TestContext.Current.CancellationToken
            );
        }

        Assert.Empty(_store.Recorded);
    }

    [Fact]
    public async Task DoesNotRecordOtherProviderWhenOnlyYoutubeIsActive()
    {
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        var recorder = CreateRecorder();

        await recorder.RecordFailureAsync(
            CookieProvider.YandexMusic,
            "https://music.yandex.ru/album/1/track/2",
            TestContext.Current.CancellationToken
        );

        Assert.Empty(_store.Recorded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SkipsBlankTargets(string? target)
    {
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        var recorder = CreateRecorder();

        await recorder.RecordFailureAsync(
            CookieProvider.YouTube,
            target,
            TestContext.Current.CancellationToken
        );

        Assert.Empty(_store.Recorded);
    }

    [Fact]
    public async Task SkipsTargetsLongerThanColumnLimit()
    {
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        var recorder = CreateRecorder();

        await recorder.RecordFailureAsync(
            CookieProvider.YouTube,
            "https://www.youtube.com/watch?v=" + new string('a', 1024),
            TestContext.Current.CancellationToken
        );

        Assert.Empty(_store.Recorded);
    }

    [Fact]
    public async Task StoreFailureIsSwallowed()
    {
        _runtime.Snapshot = Snapshot(managedProvider: CookieProvider.YouTube);
        _store.FailAll = true;
        var recorder = CreateRecorder();

        await recorder.RecordFailureAsync(
            CookieProvider.YouTube,
            "https://www.youtube.com/watch?v=i9lYwVm1NDg",
            TestContext.Current.CancellationToken
        );

        Assert.Single(_store.Recorded);
    }

    private CookieProbeTargetRecorder CreateRecorder() =>
        new(_store, _runtime, _time, NullLogger<CookieProbeTargetRecorder>.Instance);

    private static ManagedCookiesSnapshot Snapshot(
        CookieProvider? managedProvider = null,
        bool activeFileReady = true,
        bool decryptable = true,
        bool environmentFallback = false
    )
    {
        var providers = Enum.GetValues<CookieProvider>()
            .Select(provider =>
                provider == managedProvider
                    ? new ManagedCookieProviderState(
                        provider,
                        true,
                        decryptable,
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
            HasManagedRows: managedProvider is not null,
            HasUsableManagedRows: managedProvider is not null && decryptable,
            ActiveFileReady: activeFileReady,
            EnvironmentFallbackConfigured: environmentFallback,
            EnvironmentCookiesFile: environmentFallback ? "/run/secrets/env-cookies.txt" : null,
            ProbeTargetCounts: Enum.GetValues<CookieProvider>()
                .ToDictionary(provider => provider, _ => 0)
        );
    }

    private sealed class StubRuntime : IManagedCookieRuntime
    {
        public ManagedCookiesSnapshot Snapshot { get; set; } =
            CookieProbeTargetRecorderTests.Snapshot();

        public ManagedCookiesSnapshot GetSnapshot() => Snapshot;

        public CookieSourceResolution Resolve() => new(CookieSourceKind.None, null);

        public Task RefreshAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void MarkDatabaseUnavailable() { }
    }
}
