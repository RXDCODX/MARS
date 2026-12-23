using Grpc.Core;
using MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Twitch.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Tests.EmojiRoulette;

/// <summary>
/// Кэш каталога эмодзи: только глобальные Twitch, десять минут жизни и пустой
/// ответ при недоступности MARS.Twitch.
/// </summary>
public class EmojiCatalogCacheTests
{
    private readonly Mock<ITwitchApi> _twitch = new();
    private readonly Mock<IMarsGrpcClient> _grpc = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
    );

    public EmojiCatalogCacheTests() => _grpc.Setup(client => client.Twitch).Returns(_twitch.Object);

    [Fact]
    public async Task OnlyGlobalTwitchEmotesAreKept()
    {
        SetupCatalog([
            Item("twitch", "global", "Kappa"),
            Item("twitch", "channel", "LocalEmote"),
            Item("seventv", "global", "OtherEmote"),
            Item("Twitch", "Global", "Keepo"),
        ]);

        var catalog = await CreateCache().GetCatalogAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, catalog.Count);
        Assert.All(
            catalog,
            item =>
            {
                Assert.Equal("twitch", item.Provider, ignoreCase: true);
                Assert.Equal("global", item.Scope, ignoreCase: true);
            }
        );
    }

    [Fact]
    public async Task CatalogIsCachedForTenMinutes()
    {
        SetupCatalog([Item("twitch", "global", "Kappa")]);
        var cache = CreateCache();
        var ct = TestContext.Current.CancellationToken;

        await cache.GetCatalogAsync(ct);
        await cache.GetCatalogAsync(ct);
        _twitch.Verify(
            twitch => twitch.GetEmoteCatalogAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );

        _time.Advance(TimeSpan.FromMinutes(11));
        await cache.GetCatalogAsync(ct);
        _twitch.Verify(
            twitch => twitch.GetEmoteCatalogAsync(It.IsAny<CancellationToken>()),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task EmptyCatalogIsNotCached()
    {
        _twitch
            .SetupSequence(twitch => twitch.GetEmoteCatalogAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<EmoteCatalogItemDto>())
            .ReturnsAsync([Item("twitch", "global", "Kappa")]);
        var cache = CreateCache();
        var ct = TestContext.Current.CancellationToken;

        Assert.Empty(await cache.GetCatalogAsync(ct));
        Assert.Single(await cache.GetCatalogAsync(ct));
    }

    [Fact]
    public async Task UnavailableCatalogReturnsEmptyList()
    {
        _twitch
            .Setup(twitch => twitch.GetEmoteCatalogAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "twitch down")));

        var catalog = await CreateCache().GetCatalogAsync(TestContext.Current.CancellationToken);

        Assert.Empty(catalog);
    }

    private EmojiCatalogCache CreateCache() =>
        new(_grpc.Object, _time, NullLogger<EmojiCatalogCache>.Instance);

    private void SetupCatalog(IReadOnlyList<EmoteCatalogItemDto> catalog) =>
        _twitch
            .Setup(twitch => twitch.GetEmoteCatalogAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(catalog);

    private static EmoteCatalogItemDto Item(string provider, string scope, string name) =>
        new()
        {
            Provider = provider,
            Scope = scope,
            EmoteId = name,
            Name = name,
        };
}
