using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Settings;
using MARS.Shared.Kernel.Text;
using MARS.Telegram.Infrastructure.MTProto.LinkRules;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Снимок правил замены ссылок из MARS.Settings: TTL-кэш и откат на прошлое
/// значение при сбое gRPC.
/// </summary>
public class GrpcLinkRuleProviderTests
{
    private static readonly LinkRuleDefinition Rule = new(
        Guid.NewGuid(),
        1,
        true,
        "https://x.com",
        "https://fixupx.com",
        LinkRuleAction.Reply,
        LinkRulePlatform.Telegram,
        LinkRuleChatScope.All,
        false,
        []
    );

    [Fact]
    public async Task Снимок_Кэшируется_До_Истечения_Ttl()
    {
        var clock = new TestClock(DateTimeOffset.UnixEpoch);
        var api = new Mock<ILinkRulesApi>();
        api.Setup(settings => settings.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesSnapshot(true, [Rule]));
        var provider = CreateProvider(api, clock);

        var first = await provider.GetAsync(TestContext.Current.CancellationToken);
        var second = await provider.GetAsync(TestContext.Current.CancellationToken);

        Assert.True(first.MasterEnabled);
        Assert.Same(first, second);
        api.Verify(
            settings => settings.GetLinkRulesAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );

        clock.Advance(TimeSpan.FromSeconds(46));
        await provider.GetAsync(TestContext.Current.CancellationToken);

        api.Verify(
            settings => settings.GetLinkRulesAsync(It.IsAny<CancellationToken>()),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task При_Сбое_Возвращается_Прошлый_Снимок()
    {
        var clock = new TestClock(DateTimeOffset.UnixEpoch);
        var api = new Mock<ILinkRulesApi>();
        api.SetupSequence(settings => settings.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LinkRulesSnapshot(true, [Rule]))
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "settings is down")));
        var provider = CreateProvider(api, clock);

        await provider.GetAsync(TestContext.Current.CancellationToken);
        clock.Advance(TimeSpan.FromSeconds(46));
        var fallback = await provider.GetAsync(TestContext.Current.CancellationToken);

        Assert.True(fallback.MasterEnabled);
        Assert.Single(fallback.Rules);
    }

    [Fact]
    public async Task Без_Прошлого_Снимка_Сбой_Даёт_Пустые_Правила()
    {
        var clock = new TestClock(DateTimeOffset.UnixEpoch);
        var api = new Mock<ILinkRulesApi>();
        api.Setup(settings => settings.GetLinkRulesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "settings is down")));
        var provider = CreateProvider(api, clock);

        var view = await provider.GetAsync(TestContext.Current.CancellationToken);

        Assert.False(view.MasterEnabled);
        Assert.Empty(view.Rules);
    }

    private static GrpcLinkRuleProvider CreateProvider(Mock<ILinkRulesApi> api, TimeProvider clock)
    {
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.Setup(client => client.Settings).Returns(api.Object);

        return new GrpcLinkRuleProvider(
            grpc.Object,
            clock,
            NullLogger<GrpcLinkRuleProvider>.Instance
        );
    }

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }
}
