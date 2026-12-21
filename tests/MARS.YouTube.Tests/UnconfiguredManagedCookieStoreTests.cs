using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;

namespace MARS.YouTube.Tests;

public sealed class UnconfiguredManagedCookieStoreTests
{
    [Fact]
    public async Task EveryStoreOperationReportsStorageUnavailable()
    {
        var store = new UnconfiguredManagedCookieStore();
        var cancellationToken = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        var jar = new NewManagedCookieJar(
            CookieProvider.YouTube,
            "protected-payload",
            1,
            ["youtube.com"],
            now,
            now,
            "verified",
            "ok"
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.EnsureReadyAsync(cancellationToken)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.LoadAllAsync(cancellationToken)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.SaveAsync(jar, cancellationToken)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.TryUpdateVerificationAsync(
                CookieProviderIdsConstants.YouTube,
                1,
                "verified",
                "ok",
                now,
                cancellationToken
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.DeleteAsync(CookieProviderIdsConstants.YouTube, 1, cancellationToken)
        );
    }

    [Fact]
    public void TryParseSlugRecognizesKnownProvidersAndRejectsUnknown()
    {
        Assert.True(CookieProviderIds.TryParseSlug(" youtube ", out var youtube));
        Assert.Equal(CookieProvider.YouTube, youtube);

        Assert.True(CookieProviderIds.TryParseSlug("Yandex-Music", out var yandex));
        Assert.Equal(CookieProvider.YandexMusic, yandex);

        Assert.False(CookieProviderIds.TryParseSlug("soundcloud", out _));
    }

    [Fact]
    public void CookieStorageRetryIntervalNeverFallsBelowOneSecond()
    {
        Assert.Equal(TimeSpan.FromSeconds(5), new YouTubeOptions().CookieStorageRetryInterval);

        var invalid = new YouTubeOptions { CookieStorageRetrySeconds = 0 };

        Assert.Equal(TimeSpan.FromSeconds(1), invalid.CookieStorageRetryInterval);
    }
}
