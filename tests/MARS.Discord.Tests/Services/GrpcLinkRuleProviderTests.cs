using MARS.Discord.Infrastructure.Services.LinkRules;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Settings;
using MARS.Shared.Kernel.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Кэш правил замены ссылок: 45 секунд, последний удачный снимок при сбое
/// gRPC и пустой набор, если удачного снимка ещё не было.
/// </summary>
public class GrpcLinkRuleProviderTests
{
    [Fact]
    public async Task SnapshotIsReusedWithinLifetime()
    {
        var (provider, api, _) = Create();
        api.Setup(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesSnapshot(true, []));

        var first = await provider.GetAsync(TestContext.Current.CancellationToken);
        var second = await provider.GetAsync(TestContext.Current.CancellationToken);

        Assert.Same(first, second);
        api.Verify(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SnapshotIsRefreshedAfterLifetime()
    {
        var (provider, api, time) = Create();
        api.Setup(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesSnapshot(true, []));

        await provider.GetAsync(TestContext.Current.CancellationToken);
        time.UtcNow = time.UtcNow.AddSeconds(46);
        await provider.GetAsync(TestContext.Current.CancellationToken);

        api.Verify(
            client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task FailureKeepsLastSuccessfulSnapshot()
    {
        var (provider, api, time) = Create();
        api.SetupSequence(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesSnapshot(true, []))
            .ThrowsAsync(new InvalidOperationException("gRPC недоступен"));

        var first = await provider.GetAsync(TestContext.Current.CancellationToken);
        time.UtcNow = time.UtcNow.AddSeconds(46);
        var fallback = await provider.GetAsync(TestContext.Current.CancellationToken);

        Assert.Same(first, fallback);
    }

    [Fact]
    public async Task FailureWithoutSnapshotReturnsEmpty()
    {
        var (provider, api, _) = Create();
        api.Setup(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("gRPC недоступен"));

        var view = await provider.GetAsync(TestContext.Current.CancellationToken);

        Assert.False(view.MasterEnabled);
        Assert.Empty(view.Rules);
    }

    [Fact]
    public async Task FailureIsNotCachedAsEmptySuccess()
    {
        var (provider, api, _) = Create();
        api.SetupSequence(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("gRPC недоступен"))
            .ReturnsAsync(new LinkRulesSnapshot(true, [Rule()]));

        var failed = await provider.GetAsync(TestContext.Current.CancellationToken);
        var recovered = await provider.GetAsync(TestContext.Current.CancellationToken);

        Assert.Empty(failed.Rules);
        Assert.Equal("https://fixupx.example/$1", Assert.Single(recovered.Rules).Replacement);
        api.Verify(
            client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task TryLoadReturnsNullWhenSourceUnavailable()
    {
        var (provider, api, _) = Create();
        api.Setup(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("gRPC недоступен"));

        var view = await provider.TryLoadAsync(TestContext.Current.CancellationToken);

        Assert.Null(view);
    }

    [Fact]
    public async Task TryLoadDoesNotFallBackToStaleCachedSnapshot()
    {
        var (provider, api, time) = Create();
        api.SetupSequence(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesSnapshot(true, [Rule()]))
            .ThrowsAsync(new InvalidOperationException("gRPC недоступен"));

        var cached = await provider.GetAsync(TestContext.Current.CancellationToken);
        time.UtcNow = time.UtcNow.AddSeconds(46);

        var loaded = await provider.TryLoadAsync(TestContext.Current.CancellationToken);
        var liveFallback = await provider.GetAsync(TestContext.Current.CancellationToken);

        Assert.Null(loaded);
        Assert.Same(cached, liveFallback);
    }

    [Fact]
    public async Task TryLoadReturnsLoadedEmptySnapshot()
    {
        var (provider, api, _) = Create();
        api.Setup(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesSnapshot(false, []));

        var view = await provider.TryLoadAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(view);
        Assert.False(view.MasterEnabled);
        Assert.Empty(view.Rules);
    }

    [Fact]
    public async Task TryLoadRefreshesSnapshotForBackfill()
    {
        var (provider, api, _) = Create();
        api.SetupSequence(client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("gRPC недоступен"))
            .ReturnsAsync(new LinkRulesSnapshot(true, [Rule()]));

        var failed = await provider.TryLoadAsync(TestContext.Current.CancellationToken);
        var loaded = await provider.TryLoadAsync(TestContext.Current.CancellationToken);

        Assert.Null(failed);
        Assert.NotNull(loaded);
        Assert.Single(loaded.Rules);
        api.Verify(
            client => client.GetLinkRulesAsync(It.IsAny<CancellationToken>()),
            Times.Exactly(2)
        );
    }

    private static LinkRuleDefinition Rule() =>
        new(
            Guid.NewGuid(),
            0,
            true,
            @"https?://(?:www\.)?twitter\.com/(\S+)",
            "https://fixupx.example/$1",
            LinkRuleAction.Reply,
            LinkRulePlatform.Discord,
            LinkRuleChatScope.All,
            false,
            []
        );

    private static (
        GrpcLinkRuleProvider Provider,
        Mock<ILinkRulesApi> Api,
        ManualTimeProvider Time
    ) Create()
    {
        var api = new Mock<ILinkRulesApi>();
        var client = new Mock<IMarsGrpcClient>();
        client.SetupGet(grpc => grpc.Settings).Returns(api.Object);

        var time = new ManualTimeProvider();
        var provider = new GrpcLinkRuleProvider(
            client.Object,
            time,
            NullLogger<GrpcLinkRuleProvider>.Instance
        );

        return (provider, api, time);
    }
}
