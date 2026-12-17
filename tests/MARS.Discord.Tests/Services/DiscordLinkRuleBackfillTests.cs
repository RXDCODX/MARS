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
/// Догон сообщений, пропущенных пока бот был офлайн: выбор каналов, окно 72
/// часа, идемпотентность по ответу бота и переиспользование общего пути
/// «оценка → действие».
/// </summary>
public class DiscordLinkRuleBackfillTests
{
    private const string TwitterLink = "https://twitter.com/x/status/1";
    private const string FixedLink = "https://fixupx.com/x/status/1";

    private const ulong GuildId = 1;
    private const ulong ChannelId = 10;
    private const ulong MessageId = 100;

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void CollectsChannelsAcrossEnabledDiscordRules()
    {
        var view = new LinkRulesView(
            true,
            [
                Rule(
                    chats:
                    [
                        new LinkRuleChatRef(LinkRulePlatform.Telegram, "15", "telegram"),
                        Chat("10"),
                        Chat("16"),
                        Chat("not-a-number"),
                        Chat("0"),
                    ]
                ),
                Rule(isEnabled: false, chats: [Chat("11")]),
                Rule(platforms: LinkRulePlatform.Telegram, chats: [Chat("12")]),
                Rule(chatScope: LinkRuleChatScope.All, chats: [Chat("13")]),
                Rule(chatScope: LinkRuleChatScope.Blacklist, chats: [Chat("20")]),
            ]
        );

        var channels = DiscordLinkRuleReplacer.CollectBackfillChannels(view, [20UL, 30UL, 40UL]);

        Assert.Equal([10UL, 16UL, 20UL, 30UL, 40UL], channels);
    }

    [Fact]
    public void BlacklistCollectsGuildChannelsExceptListedDiscordChats()
    {
        var view = new LinkRulesView(
            true,
            [
                Rule(
                    chatScope: LinkRuleChatScope.Blacklist,
                    chats:
                    [
                        Chat("30"),
                        new LinkRuleChatRef(LinkRulePlatform.Telegram, "20", "telegram"),
                    ]
                ),
            ]
        );

        var channels = DiscordLinkRuleReplacer.CollectBackfillChannels(view, [20UL, 30UL, 40UL]);

        Assert.Equal([20UL, 40UL], channels);
    }

    [Fact]
    public void DisabledMasterCollectsNothing()
    {
        var channels = DiscordLinkRuleReplacer.CollectBackfillChannels(
            new LinkRulesView(false, [Rule(chatScope: LinkRuleChatScope.All)]),
            [20UL]
        );

        Assert.Empty(channels);
    }

    [Fact]
    public async Task MasterDisabledSkipsBackfill()
    {
        var context = new Harness(
            new LinkRulesView(false, [Rule(chatScope: LinkRuleChatScope.All)])
        );

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(0, 0, 0), report);
        context.VerifyNothing();
        context.Gateway.Verify(
            gateway => gateway.ListGuildTextChannelsAsync(It.IsAny<CancellationToken>()),
            Times.Never
        );
        context.Gateway.Verify(
            gateway =>
                gateway.GetChannelMessagesAsync(
                    It.IsAny<ulong>(),
                    It.IsAny<ulong>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task WhitelistOnlyDoesNotListGuildTextChannels()
    {
        var context = new Harness(View(Rule()));

        await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        context.Gateway.Verify(
            gateway => gateway.ListGuildTextChannelsAsync(It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task AllScopeBackfillsUnlistedGuildChannelWithRuleAction()
    {
        const ulong unlistedChannelId = 1524029812459573348;
        const ulong messageId = 1582827450906316851;

        var context = new Harness(
            View(Rule(LinkRuleAction.DeleteAndPost, chatScope: LinkRuleChatScope.All))
        );
        context.GuildChannels =
        [
            new DiscordChannelOption("1524029812459573348", "guild / #general"),
            new DiscordChannelOption("not-a-number", "guild / #broken"),
            new DiscordChannelOption("0", "guild / #zero"),
        ];
        context.MessagesByChannel[unlistedChannelId] =
        [
            History(messageId, channelId: unlistedChannelId),
        ];

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 1), report);
        context.Gateway.Verify(
            gateway => gateway.ListGuildTextChannelsAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
        context.Gateway.Verify(
            gateway =>
                gateway.DeleteMessageAsync(
                    unlistedChannelId,
                    messageId,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        context.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    unlistedChannelId,
                    It.Is<string>(text => text.Contains(FixedLink, StringComparison.Ordinal)),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task BlacklistSkipsExcludedChannelAndBackfillsOtherGuildChannel()
    {
        const ulong excludedChannelId = 30;
        const ulong includedChannelId = 40;

        var context = new Harness(
            View(Rule(chatScope: LinkRuleChatScope.Blacklist, chats: [Chat("30")]))
        );
        context.GuildChannels =
        [
            new DiscordChannelOption("30", "guild / #excluded"),
            new DiscordChannelOption("40", "guild / #included"),
        ];
        context.MessagesByChannel[excludedChannelId] =
        [
            History(MessageId, channelId: excludedChannelId),
        ];
        context.MessagesByChannel[includedChannelId] =
        [
            History(MessageId + 1, channelId: includedChannelId),
        ];

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 1), report);
        context.Gateway.Verify(
            gateway =>
                gateway.GetChannelMessagesAsync(
                    excludedChannelId,
                    It.IsAny<ulong>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        context.Gateway.Verify(
            gateway =>
                gateway.SendReplyAsync(
                    includedChannelId,
                    It.Is<string>(text => text.Contains(FixedLink, StringComparison.Ordinal)),
                    MessageId + 1,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task GuildChannelListFailureFallsBackToWhitelistChannels()
    {
        var context = new Harness(
            View(Rule(chatScope: LinkRuleChatScope.All), Rule(chats: [Chat("10")]))
        );
        context.ListChannelsFailure = true;
        context.MessagesByChannel[ChannelId] = [History(MessageId)];

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 1), report);
        context.VerifyReply();
    }

    [Fact]
    public async Task BackfillsRecentMessage()
    {
        var context = new Harness(View(Rule()));
        context.MessagesByChannel[ChannelId] = [History(MessageId)];

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 1), report);
        context.VerifyReply();
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "link-rules"
                        && entry.Action == "discord-backfill-completed"
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task UsesRuleActionFromSharedPath()
    {
        var context = new Harness(View(Rule(LinkRuleAction.DeleteAndPost)));
        context.MessagesByChannel[ChannelId] = [History(MessageId)];

        await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        context.Gateway.Verify(
            gateway =>
                gateway.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>()),
            Times.Once
        );
        context.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    ChannelId,
                    It.Is<string>(text => text.Contains(FixedLink, StringComparison.Ordinal)),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task SkipsMessagesOlderThanWindow()
    {
        var context = new Harness(View(Rule()));
        context.MessagesByChannel[ChannelId] =
        [
            History(MessageId, timestamp: Now - TimeSpan.FromHours(72) - TimeSpan.FromMinutes(1)),
        ];

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 0, 0), report);
        context.VerifyNothing();
    }

    [Fact]
    public async Task SkipsMessageWhenBotAlreadyReplied()
    {
        var context = new Harness(View(Rule()));
        context.MessagesByChannel[ChannelId] = [History(MessageId)];
        context.HasOwnReply = true;

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 0), report);
        context.VerifyNothing();
    }

    /// <summary>
    /// Если проверить наличие ответа не удалось, канал пропускается: слепой ответ
    /// после рестарта публикует вторую копию ссылки.
    /// </summary>
    [Fact]
    public async Task SkipsChannelWhenOwnReplyCheckFails()
    {
        var context = new Harness(View(Rule()));
        context.MessagesByChannel[ChannelId] = [History(MessageId)];
        context.HasOwnReplyFailure = true;

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 0), report);
        context.VerifyNothing();
    }

    [Fact]
    public async Task SkipsOwnAndIgnoredBotMessages()
    {
        var context = new Harness(View(Rule(ignoreBots: true)));
        context.MessagesByChannel[ChannelId] =
        [
            History(MessageId, isOwnMessage: true),
            History(MessageId + 1, isBot: true),
        ];

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 0, 0), report);
        context.VerifyNothing();
    }

    [Fact]
    public async Task ContinuesAfterChannelFailure()
    {
        const ulong otherChannelId = 11;

        var context = new Harness(View(Rule(chats: [Chat("10"), Chat("11")])));
        context.MessagesByChannel[otherChannelId] =
        [
            History(MessageId + 1, channelId: otherChannelId),
        ];
        context.MessagesByChannel[ChannelId] = [];
        context.ChannelFailure = ChannelId;

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, report.Channels);
        Assert.Equal(1, report.Answered);
        context.Gateway.Verify(
            gateway =>
                gateway.SendReplyAsync(
                    otherChannelId,
                    It.Is<string>(text => text.Contains(FixedLink, StringComparison.Ordinal)),
                    MessageId + 1,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    private static LinkRulesView View(params LinkRuleDefinition[] rules) => new(true, rules);

    private static LinkRuleChatRef Chat(string externalId) =>
        new(LinkRulePlatform.Discord, externalId, "general");

    private static LinkRuleDefinition Rule(
        LinkRuleAction action = LinkRuleAction.Reply,
        bool isEnabled = true,
        LinkRulePlatform platforms = LinkRulePlatform.Discord,
        LinkRuleChatScope chatScope = LinkRuleChatScope.Whitelist,
        IReadOnlyList<LinkRuleChatRef>? chats = null,
        bool ignoreBots = false
    ) =>
        new(
            Guid.NewGuid(),
            0,
            isEnabled,
            @"https?://(?:www\.)?twitter\.com/(\S+)",
            "https://fixupx.com/$1",
            action,
            platforms,
            chatScope,
            ignoreBots,
            chats ?? [Chat("10")]
        );

    private static DiscordHistoryMessage History(
        ulong messageId,
        string text = "смотри " + TwitterLink,
        ulong channelId = ChannelId,
        bool isBot = false,
        bool isOwnMessage = false,
        bool hasAttachments = false,
        DateTimeOffset? timestamp = null
    ) =>
        new(
            messageId,
            GuildId,
            channelId,
            "general",
            1000,
            "pyro",
            "Pyro",
            isBot,
            null,
            text,
            timestamp ?? Now - TimeSpan.FromMinutes(30),
            hasAttachments,
            isOwnMessage
        );

    private sealed class Harness
    {
        public Harness(LinkRulesView view)
        {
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
                            channelId == ChannelFailure ? throw new HttpRequestException("boom")
                            : MessagesByChannel.TryGetValue(channelId, out var messages) ? messages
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
                .ReturnsAsync(() =>
                    HasOwnReplyFailure ? throw new HttpRequestException("boom") : HasOwnReply
                );
            Gateway
                .Setup(gateway => gateway.ListGuildTextChannelsAsync(It.IsAny<CancellationToken>()))
                .Returns(
                    (CancellationToken _) =>
                        ListChannelsFailure
                            ? throw new HttpRequestException("boom")
                            : Task.FromResult(GuildChannels)
                );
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
            Gateway
                .Setup(gateway =>
                    gateway.SendMessageAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<string>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(() => DiscordOperationResult.Ok());
            Gateway
                .Setup(gateway =>
                    gateway.DeleteMessageAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<ulong>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(() => DiscordOperationResult.Ok());

            Replacer = new DiscordLinkRuleReplacer(
                Gateway.Object,
                new StubLinkRuleProvider(view),
                Clock,
                Activity.Object,
                NullLogger<DiscordLinkRuleReplacer>.Instance
            );
        }

        public Mock<IDiscordGatewayService> Gateway { get; } = new();

        public Mock<IBusinessActivityLogger> Activity { get; } = new();

        public DiscordLinkRuleReplacer Replacer { get; }

        public ManualTimeProvider Clock { get; } = new() { UtcNow = Now };

        public Dictionary<ulong, IReadOnlyList<DiscordHistoryMessage>> MessagesByChannel { get; } =
        [];

        public IReadOnlyList<DiscordChannelOption> GuildChannels { get; set; } = [];

        public bool ListChannelsFailure { get; set; }

        public bool HasOwnReply { get; set; }

        public bool HasOwnReplyFailure { get; set; }

        public ulong? ChannelFailure { get; set; }

        public void VerifyReply() =>
            Gateway.Verify(
                gateway =>
                    gateway.SendReplyAsync(
                        ChannelId,
                        It.Is<string>(text => text.Contains(FixedLink, StringComparison.Ordinal)),
                        MessageId,
                        It.IsAny<CancellationToken>()
                    ),
                Times.Once
            );

        public void VerifyNothing()
        {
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
            Gateway.Verify(
                gateway =>
                    gateway.SendMessageAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<string>(),
                        It.IsAny<CancellationToken>()
                    ),
                Times.Never
            );
            Gateway.Verify(
                gateway =>
                    gateway.DeleteMessageAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<ulong>(),
                        It.IsAny<CancellationToken>()
                    ),
                Times.Never
            );
        }
    }

    private sealed class StubLinkRuleProvider(LinkRulesView view) : ILinkRuleProvider
    {
        public Task<LinkRulesView> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(view);
    }
}
