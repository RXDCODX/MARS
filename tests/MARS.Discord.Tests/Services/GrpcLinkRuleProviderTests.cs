using MARS.Discord.Infrastructure.Services.LinkRules;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Settings;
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
