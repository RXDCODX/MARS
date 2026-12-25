using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.LinkRules;
using MARS.Shared.Constants.Discord;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Замена ссылок в сообщениях гильдий: режимы ответа и удаления, дедуп,
/// фильтры движка и переменные шаблона.
/// </summary>
public class DiscordLinkRuleReplacerTests
{
    private const string TwitterLink = "https://twitter.com/x/status/1";
    private const string FixedLink = "https://fixupx.com/x/status/1";

    private const ulong GuildId = 1;
    private const ulong ChannelId = 10;
    private const ulong MessageId = 100;
    private const ulong AuthorId = 1000;

    private static LinkRuleDefinition Rule(
        LinkRuleAction action = LinkRuleAction.Reply,
        string pattern = @"https?://(?:www\.)?twitter\.com/(\S+)",
        string replacement = "https://fixupx.com/$1",
        LinkRulePlatform platforms = LinkRulePlatform.Discord,
        LinkRuleChatScope chatScope = LinkRuleChatScope.All,
        IReadOnlyList<LinkRuleChatRef>? chats = null,
        bool ignoreBots = false,
        int order = 0
    ) =>
        new(
            Guid.NewGuid(),
            order,
            true,
            pattern,
            replacement,
            action,
            platforms,
            chatScope,
            ignoreBots,
            chats ?? []
        );

    [Fact]
    public async Task ReplyModeSendsReplyOnly()
    {
        var context = new Harness(View(Rule()));

        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);

        context.VerifyReply();
        context.Gateway.Verify(
            gateway =>
                gateway.DeleteMessageAsync(
                    It.IsAny<ulong>(),
                    It.IsAny<ulong>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "link-rules"
                        && entry.Action == "discord-replacement-applied"
                        && entry.SubjectId == MessageId.ToString()
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DeleteAndPostDeletesThenSends()
    {
        var context = new Harness(View(Rule(LinkRuleAction.DeleteAndPost)));

        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);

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
        context.Gateway.Verify(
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

    [Fact]
    public async Task DeleteElseReplyFallsBackToReplyWhenDeleteFails()
    {
        var context = new Harness(View(Rule(LinkRuleAction.DeleteElseReply)));
        context.DeleteResult = DiscordOperationResult.Bad("Нет прав");

        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);

        context.VerifyReply();
        context.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    It.IsAny<ulong>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task DeleteAndPostDoesNotPublishWhenDeleteFails()
    {
        var context = new Harness(View(Rule(LinkRuleAction.DeleteAndPost)));
        context.DeleteResult = DiscordOperationResult.Bad("Нет прав");

        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);

        context.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    It.IsAny<ulong>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        context.Gateway.Verify(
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

    [Fact]
    public async Task AttachmentsForceReplyInsteadOfDelete()
    {
        var context = new Harness(View(Rule(LinkRuleAction.DeleteAndPost)));

        await context.Replacer.HandleAsync(
            Message(hasAttachments: true),
            TestContext.Current.CancellationToken
        );

        context.VerifyReply();
        context.Gateway.Verify(
            gateway =>
                gateway.DeleteMessageAsync(
                    It.IsAny<ulong>(),
                    It.IsAny<ulong>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task SameMessageIsHandledOnce()
    {
        var context = new Harness(View(Rule()));

        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);
        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);

        context.VerifyReply();
    }

    [Fact]
    public async Task MasterDisabledDoesNothing()
    {
        var context = new Harness(new LinkRulesView(false, [Rule()]));

        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);

        context.VerifyNothing();
    }

    [Fact]
    public async Task RuleForAnotherPlatformDoesNothing()
    {
        var context = new Harness(View(Rule(platforms: LinkRulePlatform.Telegram)));

        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);

        context.VerifyNothing();
    }

    [Fact]
    public async Task RuleWithoutVariableValueIsSkipped()
    {
        var context = new Harness(View(Rule(replacement: "https://fixupx.com/{replyToId}")));

        await context.Replacer.HandleAsync(
            Message(replyToId: null),
            TestContext.Current.CancellationToken
        );

        context.VerifyNothing();
    }

    [Fact]
    public async Task WhitelistOutsideChannelDoesNothing()
    {
        var context = new Harness(
            View(
                Rule(
                    chatScope: LinkRuleChatScope.Whitelist,
                    chats: [new LinkRuleChatRef(LinkRulePlatform.Discord, "999", "other")]
                )
            )
        );

        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);

        context.VerifyNothing();
    }

    [Fact]
    public async Task BlacklistOfChannelDoesNothing()
    {
        var context = new Harness(
            View(
                Rule(
                    chatScope: LinkRuleChatScope.Blacklist,
                    chats:
                    [
                        new LinkRuleChatRef(
                            LinkRulePlatform.Discord,
                            ChannelId.ToString(),
                            "general"
                        ),
                    ]
                )
            )
        );

        await context.Replacer.HandleAsync(Message(), TestContext.Current.CancellationToken);

        context.VerifyNothing();
    }

    [Fact]
    public async Task BotAuthorIsIgnoredWhenRuleIgnoresBots()
    {
        var context = new Harness(View(Rule(ignoreBots: true)));

        await context.Replacer.HandleAsync(
            Message(isBot: true),
            TestContext.Current.CancellationToken
        );

        context.VerifyNothing();
    }

    [Fact]
    public async Task EmptyTextDoesNothing()
    {
        var context = new Harness(View(Rule()));

        await context.Replacer.HandleAsync(
            Message(text: "   "),
            TestContext.Current.CancellationToken
        );

        context.VerifyNothing();
    }

    [Fact]
    public async Task OwnMessageIsSkipped()
    {
        var context = new Harness(View(Rule()));

        await context.Replacer.HandleAsync(
            Message(isOwnMessage: true),
            TestContext.Current.CancellationToken
        );

        context.VerifyNothing();
    }

    [Fact]
    public void VariablesMatchCatalog()
    {
        var variables = DiscordLinkRuleReplacer.BuildVariables(
            Message(replyToId: 555),
            new ManualTimeProvider()
        );

        Assert.True(
            DiscordLinkRuleVariables
                .Catalog.Select(variable => variable.Name)
                .ToHashSet(StringComparer.Ordinal)
                .SetEquals(variables.Keys)
        );

        Assert.Equal("<#10>", variables["channelMention"]);
        Assert.Equal("<@1000>", variables["userMention"]);
        Assert.Equal("https://discord.com/channels/1/10/100", variables["messageLink"]);
        Assert.Equal("555", variables["replyToId"]);
        Assert.Equal("guild", variables["chatType"]);
        Assert.Equal("false", variables["isBot"]);
        Assert.Equal("14.12.2026", variables["date"]);
        Assert.Equal("09:30", variables["time"]);
    }

    [Fact]
    public void VariablesWithoutReplyOrGuildAreNull()
    {
        var variables = DiscordLinkRuleReplacer.BuildVariables(
            Message(replyToId: null) with
            {
                GuildId = 0,
                Username = null,
                DisplayName = null,
                ChannelName = null,
            },
            new ManualTimeProvider()
        );

        Assert.Null(variables["replyToId"]);
        Assert.Null(variables["guildId"]);
        Assert.Null(variables["messageLink"]);
        Assert.Null(variables["username"]);
        Assert.Null(variables["displayName"]);
        Assert.Null(variables["chatTitle"]);
    }

    [Fact]
    public void ReplyTextDropsDuplicates()
    {
        var text = DiscordLinkRuleReplacer.BuildReplyText([
            new LinkRuleMatch(Guid.Empty, 0, LinkRuleAction.Reply, [FixedLink, FixedLink]),
            new LinkRuleMatch(Guid.NewGuid(), 1, LinkRuleAction.Reply, [FixedLink]),
        ]);

        Assert.Equal(FixedLink, text);
    }

    [Fact]
    public void ReplyTextIsTrimmedByWholeLines()
    {
        var longLink =
            "https://fixupx.com/"
            + new string('a', DiscordLinkRuleReplacerConstants.MaxReplyLength);

        var text = DiscordLinkRuleReplacer.BuildReplyText([
            new LinkRuleMatch(Guid.Empty, 0, LinkRuleAction.Reply, [longLink]),
        ]);

        Assert.Equal(string.Empty, text);
    }

    private static LinkRulesView View(params LinkRuleDefinition[] rules) => new(true, rules);

    private static DiscordLinkRuleMessage Message(
        string text = "смотри " + TwitterLink,
        bool isBot = false,
        bool isOwnMessage = false,
        bool hasAttachments = false,
        ulong? replyToId = null
    ) =>
        new(
            GuildId,
            ChannelId,
            "general",
            MessageId,
            AuthorId,
            "pyro",
            "Pyro",
            isBot,
            replyToId,
            text,
            hasAttachments,
            isOwnMessage
        );

    private sealed class Harness
    {
        public Harness(LinkRulesView view)
        {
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
                .ReturnsAsync(() => DeleteResult);

            Replacer = new DiscordLinkRuleReplacer(
                Gateway.Object,
                new StubLinkRuleProvider(view),
                new ManualTimeProvider(),
                Activity.Object,
                NullLogger<DiscordLinkRuleReplacer>.Instance
            );
        }

        public Mock<IDiscordGatewayService> Gateway { get; } = new();

        public Mock<IBusinessActivityLogger> Activity { get; } = new();

        public DiscordLinkRuleReplacer Replacer { get; }

        public DiscordOperationResult DeleteResult { get; set; } = DiscordOperationResult.Ok();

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

        public Task<LinkRulesView?> TryLoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<LinkRulesView?>(view);
    }
}
