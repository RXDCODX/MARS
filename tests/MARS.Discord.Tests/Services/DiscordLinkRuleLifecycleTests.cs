using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.LinkRules;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Жизненный цикл замены ссылок: подписка на события при старте, догон после
/// подключения и остановка хоста.
/// </summary>
public class DiscordLinkRuleLifecycleTests
{
    private const string TwitterLink = "https://twitter.com/x/status/1";
    private const string FixedLink = "https://fixupx.com/x/status/1";

    private const ulong GuildId = 1;
    private const ulong ChannelId = 10;
    private const ulong MessageId = 100;

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task StartRegistersHandlerOnceAndStopCompletes()
    {
        var context = new Harness(new LinkRulesView(false, []));

        await context.Replacer.StartAsync(TestContext.Current.CancellationToken);
        await context.Replacer.StartAsync(TestContext.Current.CancellationToken);

        context.Gateway.Verify(
            gateway =>
                gateway.RegisterMessageCreatedHandler(
                    It.IsAny<Func<DiscordClient, MessageCreatedEventArgs, Task>>()
                ),
            Times.Once
        );
        Assert.NotNull(context.Handler);

        await context.Replacer.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Событие без сообщения, автора и канала приходит от Discord только с живым
    /// клиентом; обработчик обязан его пропустить, а не упасть.
    /// </summary>
    [Fact]
    public async Task RegisteredHandlerSkipsIncompleteEvent()
    {
        var context = new Harness(View(Rule()));

        await context.Replacer.StartAsync(TestContext.Current.CancellationToken);

        var args = (MessageCreatedEventArgs)
            Activator.CreateInstance(typeof(MessageCreatedEventArgs), nonPublic: true)!;

        await context.Handler!(null!, args);

        context.VerifyNothing();
    }

    [Fact]
    public async Task BackfillRunsWhenGatewayIsAlreadyConnected()
    {
        var context = new Harness(View(Rule()));
        context.MessagesByChannel[ChannelId] = [History()];

        await context.Replacer.RunBackfillWhenConnectedAsync(TestContext.Current.CancellationToken);

        context.Gateway.Verify(
            gateway =>
                gateway.SendReplyAsync(
                    ChannelId,
                    It.Is<string>(text => text.Contains(FixedLink, StringComparison.Ordinal)),
                    MessageId,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    private static LinkRulesView View(params LinkRuleDefinition[] rules) => new(true, rules);

    private static LinkRuleDefinition Rule() =>
        new(
            Guid.NewGuid(),
            0,
            true,
            @"https?://(?:www\.)?twitter\.com/(\S+)",
            "https://fixupx.com/$1",
            LinkRuleAction.Reply,
            LinkRulePlatform.Discord,
            LinkRuleChatScope.Whitelist,
            false,
            [new LinkRuleChatRef(LinkRulePlatform.Discord, "10", "general")]
        );

    private static DiscordHistoryMessage History() =>
        new(
            MessageId,
            GuildId,
            ChannelId,
            "general",
            1000,
            "pyro",
            "Pyro",
            false,
            null,
            "смотри " + TwitterLink,
            Now - TimeSpan.FromMinutes(30),
            false,
            false
        );

    private sealed class Harness
    {
        public Harness(LinkRulesView view)
        {
            Gateway
                .Setup(gateway =>
                    gateway.RegisterMessageCreatedHandler(
                        It.IsAny<Func<DiscordClient, MessageCreatedEventArgs, Task>>()
                    )
                )
                .Callback<Func<DiscordClient, MessageCreatedEventArgs, Task>>(handler =>
                    Handler = handler
                );
            Gateway.SetupGet(gateway => gateway.IsConnected).Returns(() => IsConnected);
            Gateway
                .Setup(gateway =>
                    gateway.GetChannelMessagesAsync(
                        It.IsAny<ulong>(),
                        0,
                        50,
                        It.IsAny<CancellationToken>()
                    )
                )
                .Returns(
                    (ulong channelId, ulong _, int _, CancellationToken _) =>
                        Task.FromResult<IReadOnlyList<DiscordHistoryMessage>>(
                            MessagesByChannel.TryGetValue(channelId, out var messages)
                                ? messages
                                : []
                        )
                );
            Gateway
                .Setup(gateway =>
                    gateway.HasOwnReplyAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<ulong>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(false);
            Gateway
                .Setup(gateway =>
                    gateway.SendReplyAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<string>(),
                        It.IsAny<ulong>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(() => DiscordOperationResult.Ok());

            Replacer = new DiscordLinkRuleReplacer(
                Gateway.Object,
                new StubLinkRuleProvider(view),
                new ManualTimeProvider { UtcNow = Now },
                Activity.Object,
                NullLogger<DiscordLinkRuleReplacer>.Instance
            );
        }

        public Mock<IDiscordGatewayService> Gateway { get; } = new();

        public Mock<IBusinessActivityLogger> Activity { get; } = new();

        public DiscordLinkRuleReplacer Replacer { get; }

        public Func<DiscordClient, MessageCreatedEventArgs, Task>? Handler { get; private set; }

        public bool IsConnected { get; set; } = true;

        public Dictionary<ulong, IReadOnlyList<DiscordHistoryMessage>> MessagesByChannel { get; } =
        [];

        public void VerifyNothing() =>
            Gateway.Verify(
                gateway =>
                    gateway.SendReplyAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<string>(),
                        It.IsAny<ulong>(),
                        It.IsAny<CancellationToken>()
                    ),
                Times.Never
            );
    }

    private sealed class StubLinkRuleProvider(LinkRulesView view) : ILinkRuleProvider
    {
        public Task<LinkRulesView> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(view);

        public Task<LinkRulesView?> TryLoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<LinkRulesView?>(view);
    }
}
