using System.Globalization;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.LinkRules;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;
using Microsoft.Extensions.Logging;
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

    [Fact]
    public async Task RunBackfillWaitsLongerThanOldConnectionTimeoutThenBackfills()
    {
        var context = new Harness(View(Rule()));
        context.IsConnected = false;
        context.MessagesByChannel[ChannelId] = [History(MessageId)];

        var run = context.Replacer.RunBackfillWhenConnectedAsync(
            TestContext.Current.CancellationToken
        );
        await WaitUntilAsync(() => context.HasWaitingForConnectionLog);
        context.Clock.UtcNow += TimeSpan.FromMinutes(6);
        await Task.Delay(30, TestContext.Current.CancellationToken);

        Assert.False(run.IsCompleted);
        context.IsConnected = true;
        await run;

        context.VerifyReply();
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "discord-backfill-completed"
                        && entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task RunBackfillCancelledWhileWaitingForConnectionDoesNotReportSuccess()
    {
        var context = new Harness(View(Rule()));
        context.IsConnected = false;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );

        var run = context.Replacer.RunBackfillWhenConnectedAsync(cts.Token);
        await WaitUntilAsync(() => context.HasWaitingForConnectionLog);
        await cts.CancelAsync();
        await run;

        Assert.True(run.IsCompletedSuccessfully);
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "discord-backfill-completed"
                        || entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Never
        );
        Assert.DoesNotContain(
            context.Logger.Entries,
            entry => entry.Message.Contains("завершён", StringComparison.Ordinal)
        );
        context.VerifyNothing();
    }

    [Fact]
    public async Task StopCancelsWaitingBackfillAndIsIdempotent()
    {
        var context = new Harness(View(Rule()));
        context.IsConnected = false;
        context.MessagesByChannel[ChannelId] = [History(MessageId)];

        await context.Replacer.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => context.HasWaitingForConnectionLog);
        await context
            .Replacer.StopAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        await context.Replacer.StopAsync(TestContext.Current.CancellationToken);

        context.IsConnected = true;
        await Task.Delay(30, TestContext.Current.CancellationToken);

        context.VerifyNothing();
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "discord-backfill-completed"
                        || entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task ReReadsChannelAfterDisconnectDuringBackfill()
    {
        var context = new Harness(View(Rule()));
        context.MessagesByChannel[ChannelId] = [History(MessageId)];
        context.UnavailableOnce = true;

        var backfill = context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => context.HasWaitingForConnectionLog);
        Assert.False(backfill.IsCompleted);

        context.IsConnected = true;
        var report = await backfill;

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 1), report);
        Assert.Equal(2, context.GetMessagesCalls);
        context.VerifyReply();
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "discord-backfill-completed"
                        && entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task ChannelFailureLogsSanitizedErrorWithoutRawException()
    {
        const string secret = "super.secret-token-1234567890";
        var context = new Harness(View(Rule()));
        context.ChannelFailure = ChannelId;
        context.ChannelFailureMessage =
            $"Request https://discord.com/api/v10?token={secret} failed";

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 0, 0), report);
        Assert.All(
            context.Logger.Entries,
            entry =>
            {
                Assert.Null(entry.Exception);
                Assert.DoesNotContain(secret, entry.Message, StringComparison.Ordinal);
            }
        );
        Assert.Contains(
            context.Logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains(nameof(HttpRequestException), StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task WaitsForUnavailableRulesThenBackfillsMessage()
    {
        var provider = StubLinkRuleProvider.Sequence(null, null, View(Rule()));
        var context = new Harness(provider);
        context.MessagesByChannel[ChannelId] = [History(MessageId)];

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 1), report);
        Assert.Equal(3, provider.LoadAttempts);
        context.VerifyReply();
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "link-rules"
                        && entry.Action == "discord-backfill-completed"
                        && entry.Outcome == BusinessActivityOutcome.Succeeded
                        && entry.Summary == "завершил догон сообщений замены ссылок"
                    )
                ),
            Times.Once
        );
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "discord-backfill-rules-unavailable"
                        && entry.Outcome == BusinessActivityOutcome.Failed
                    )
                ),
            Times.Once
        );
        Assert.Contains(
            context.Logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("недоступны", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task EmptyRulesCompleteBackfillAsNoOp()
    {
        var provider = new StubLinkRuleProvider(View());
        var context = new Harness(provider);

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(0, 0, 0), report);
        Assert.Equal(1, provider.LoadAttempts);
        Assert.Contains(
            context.Logger.Entries,
            entry =>
                entry.Level == LogLevel.Information
                && entry.Message.Contains("пусты или выключены", StringComparison.Ordinal)
        );
        context.VerifyNothing();
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "discord-backfill-completed"
                        && entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task UnavailableRulesDoNotCompleteBackfill()
    {
        var provider = StubLinkRuleProvider.Unavailable();
        var context = new Harness(provider);
        context.Replacer.RulesRetryInitialDelay = TimeSpan.FromSeconds(5);
        context.Replacer.RulesRetryMaxDelay = TimeSpan.FromSeconds(5);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );

        var backfill = context.Replacer.BackfillAsync(cts.Token);
        await WaitUntilAsync(() => provider.LoadAttempts >= 1);
        Assert.False(backfill.IsCompleted);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => backfill);
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "discord-backfill-completed"
                        || entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Never
        );
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "discord-backfill-rules-unavailable"
                        && entry.Outcome == BusinessActivityOutcome.Failed
                    )
                ),
            Times.Once
        );
        context.VerifyNothing();
    }

    [Fact]
    public async Task RunBackfillStopsQuietlyWhenCancelledWhileRulesUnavailable()
    {
        var provider = StubLinkRuleProvider.Unavailable();
        var context = new Harness(provider);
        context.Replacer.RulesRetryInitialDelay = TimeSpan.FromSeconds(5);
        context.Replacer.RulesRetryMaxDelay = TimeSpan.FromSeconds(5);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );

        var run = context.Replacer.RunBackfillWhenConnectedAsync(cts.Token);
        await WaitUntilAsync(() => provider.LoadAttempts >= 1);
        Assert.False(run.IsCompleted);
        await cts.CancelAsync();
        await run;

        Assert.True(run.IsCompletedSuccessfully);
        context.Activity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Action == "discord-backfill-completed"
                        || entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Never
        );
        context.VerifyNothing();
    }

    [Fact]
    public async Task WaitsForReconnectDuringRulesWaitThenBackfills()
    {
        var provider = StubLinkRuleProvider.Sequence(null, View(Rule()));
        var context = new Harness(provider);
        context.MessagesByChannel[ChannelId] = [History(MessageId)];
        provider.OnAttempt = attempt =>
        {
            if (attempt == 1)
            {
                context.IsConnected = false;
            }
        };

        var backfill = context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() =>
            context.Logger.Entries.Any(entry =>
                entry.Message.Contains("ожидает подключения Discord", StringComparison.Ordinal)
            )
        );
        context.IsConnected = true;

        var report = await backfill;

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 1), report);
        Assert.Equal(2, provider.LoadAttempts);
        context.VerifyReply();
        Assert.Contains(
            context.Logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("ожидает подключения Discord", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task BackfillsTikTokMessageAndDoesNotDuplicateIt()
    {
        const ulong tiktokChannelId = 1524029812459573348;
        const ulong tiktokMessageId = 1585866271482716252;
        const string tiktokLink = "https://vt.tiktok.com/ZSsqtPHcL/";

        var rule = new LinkRuleDefinition(
            Guid.NewGuid(),
            20,
            true,
            "(?is)^(?:<@!?\\d+> : )?(.*?)https?://([A-Za-z0-9-]+\\.)?tiktok\\.com/([^\\s<>()]*)(.*)$",
            "{userMention} : $1[Tiktok](https://$2tnktok.com/$3)$4",
            LinkRuleAction.DeleteAndPost,
            LinkRulePlatform.Discord,
            LinkRuleChatScope.Whitelist,
            true,
            [
                new LinkRuleChatRef(
                    LinkRulePlatform.Discord,
                    tiktokChannelId.ToString(CultureInfo.InvariantCulture),
                    "tiktouk"
                ),
            ]
        );
        var context = new Harness(View(rule));
        context.MessagesByChannel[tiktokChannelId] =
        [
            History(
                tiktokMessageId,
                text: "<@252845192107786240> " + tiktokLink,
                channelId: tiktokChannelId
            ),
        ];

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 1), report);
        context.Gateway.Verify(
            gateway =>
                gateway.DeleteMessageAsync(
                    tiktokChannelId,
                    tiktokMessageId,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        context.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    tiktokChannelId,
                    It.Is<string>(text =>
                        text.Contains(
                            "[Tiktok](https://vt.tnktok.com/ZSsqtPHcL/)",
                            StringComparison.Ordinal
                        )
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );

        var repeated = new Harness(View(rule)) { HasOwnReply = true };
        repeated.MessagesByChannel[tiktokChannelId] = context.MessagesByChannel[tiktokChannelId];

        var repeatReport = await repeated.Replacer.BackfillAsync(
            TestContext.Current.CancellationToken
        );

        Assert.Equal(new DiscordLinkRuleBackfillReport(1, 1, 0), repeatReport);
        repeated.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    It.IsAny<ulong>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        repeated.Gateway.Verify(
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
    public async Task BackfillsTikTokAndTwitterLinksWithQueryParameters()
    {
        const ulong twitterChannelId = 11;
        const ulong tiktokChannelId = 12;
        var twitter = new LinkRuleDefinition(
            Guid.NewGuid(),
            10,
            true,
            "(?is)^(?:<@!?\\d+> : )?(.*?)https?://(?:[A-Za-z0-9-]+\\.)?(?:twitter\\.com|x\\.com)/([A-Za-z0-9_]+/status/\\d+)(?:\\?[^\\s<>()]*)?(.*)$",
            "{userMention} : $1[Twitter](https://fixupx.com/$2)$3",
            LinkRuleAction.DeleteAndPost,
            LinkRulePlatform.Discord,
            LinkRuleChatScope.Whitelist,
            true,
            [
                new LinkRuleChatRef(
                    LinkRulePlatform.Discord,
                    twitterChannelId.ToString(CultureInfo.InvariantCulture),
                    "x"
                ),
            ]
        );
        var tiktok = new LinkRuleDefinition(
            Guid.NewGuid(),
            20,
            true,
            "(?is)^(?:<@!?\\d+> : )?(.*?)https?://([A-Za-z0-9-]+\\.)?tiktok\\.com/([^\\s<>()]*)(.*)$",
            "{userMention} : $1[Tiktok](https://$2tnktok.com/$3)$4",
            LinkRuleAction.DeleteAndPost,
            LinkRulePlatform.Discord,
            LinkRuleChatScope.Whitelist,
            true,
            [
                new LinkRuleChatRef(
                    LinkRulePlatform.Discord,
                    tiktokChannelId.ToString(CultureInfo.InvariantCulture),
                    "tiktok"
                ),
            ]
        );
        var context = new Harness(View(twitter, tiktok));
        context.MessagesByChannel[twitterChannelId] =
        [
            History(
                201,
                text: "смотри https://x.com/user/status/123?s=20&t=abc",
                channelId: twitterChannelId
            ),
        ];
        context.MessagesByChannel[tiktokChannelId] =
        [
            History(
                202,
                text: "смотри https://vt.tiktok.com/ZSsqtPHcL/?_r=1&_t=abc",
                channelId: tiktokChannelId
            ),
        ];

        var report = await context.Replacer.BackfillAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new DiscordLinkRuleBackfillReport(2, 2, 2), report);
        context.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    twitterChannelId,
                    It.Is<string>(text =>
                        text.Contains(
                            "[Twitter](https://fixupx.com/user/status/123)",
                            StringComparison.Ordinal
                        ) && !text.Contains("?s=20", StringComparison.Ordinal)
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        context.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    tiktokChannelId,
                    It.Is<string>(text =>
                        text.Contains(
                            "[Tiktok](https://vt.tnktok.com/ZSsqtPHcL/?_r=1&_t=abc)",
                            StringComparison.Ordinal
                        )
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task LiveMessagesWithQueryParametersAreRewritten()
    {
        const ulong twitterChannelId = 11;
        const ulong tiktokChannelId = 12;
        var twitter = new LinkRuleDefinition(
            Guid.NewGuid(),
            10,
            true,
            "(?is)^(?:<@!?\\d+> : )?(.*?)https?://(?:[A-Za-z0-9-]+\\.)?(?:twitter\\.com|x\\.com)/([A-Za-z0-9_]+/status/\\d+)(?:\\?[^\\s<>()]*)?(.*)$",
            "{userMention} : $1[Twitter](https://fixupx.com/$2)$3",
            LinkRuleAction.DeleteAndPost,
            LinkRulePlatform.Discord,
            LinkRuleChatScope.Whitelist,
            true,
            [
                new LinkRuleChatRef(
                    LinkRulePlatform.Discord,
                    twitterChannelId.ToString(CultureInfo.InvariantCulture),
                    "x"
                ),
            ]
        );
        var tiktok = new LinkRuleDefinition(
            Guid.NewGuid(),
            20,
            true,
            "(?is)^(?:<@!?\\d+> : )?(.*?)https?://([A-Za-z0-9-]+\\.)?tiktok\\.com/([^\\s<>()]*)(.*)$",
            "{userMention} : $1[Tiktok](https://$2tnktok.com/$3)$4",
            LinkRuleAction.DeleteAndPost,
            LinkRulePlatform.Discord,
            LinkRuleChatScope.Whitelist,
            true,
            [
                new LinkRuleChatRef(
                    LinkRulePlatform.Discord,
                    tiktokChannelId.ToString(CultureInfo.InvariantCulture),
                    "tiktok"
                ),
            ]
        );
        var context = new Harness(View(twitter, tiktok));

        await context.Replacer.HandleAsync(
            LinkMessage(301, twitterChannelId, "смотри https://x.com/user/status/123?s=20&t=abc"),
            TestContext.Current.CancellationToken
        );
        await context.Replacer.HandleAsync(
            LinkMessage(
                302,
                tiktokChannelId,
                "смотри https://vt.tiktok.com/ZSsqtPHcL/?_r=1&_t=abc"
            ),
            TestContext.Current.CancellationToken
        );

        context.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    twitterChannelId,
                    It.Is<string>(text =>
                        text.Contains(
                            "[Twitter](https://fixupx.com/user/status/123)",
                            StringComparison.Ordinal
                        )
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        context.Gateway.Verify(
            gateway =>
                gateway.SendMessageAsync(
                    tiktokChannelId,
                    It.Is<string>(text =>
                        text.Contains(
                            "[Tiktok](https://vt.tnktok.com/ZSsqtPHcL/?_r=1&_t=abc)",
                            StringComparison.Ordinal
                        )
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    private static DiscordLinkRuleMessage LinkMessage(
        ulong messageId,
        ulong channelId,
        string text
    ) =>
        new(
            GuildId,
            channelId,
            "general",
            messageId,
            1000,
            "pyro",
            "Pyro",
            false,
            null,
            text,
            false,
            false
        );

    private static LinkRulesView View(params LinkRuleDefinition[] rules) => new(true, rules);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);

        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Условие не наступило за отведённое время.");
            }

            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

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
            : this(new StubLinkRuleProvider(view)) { }

        public Harness(ILinkRuleProvider provider)
        {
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
                    {
                        Interlocked.Increment(ref _getMessagesCalls);
                        if (UnavailableOnce && Interlocked.Exchange(ref _unavailableThrown, 1) == 0)
                        {
                            IsConnected = false;
                            return Task.FromException<IReadOnlyList<DiscordHistoryMessage>>(
                                new DiscordGatewayUnavailableException("Discord клиент недоступен")
                            );
                        }

                        return channelId == ChannelFailure
                            ? Task.FromException<IReadOnlyList<DiscordHistoryMessage>>(
                                new HttpRequestException(ChannelFailureMessage)
                            )
                            : Task.FromResult<IReadOnlyList<DiscordHistoryMessage>>(
                                MessagesByChannel.TryGetValue(channelId, out var messages)
                                    ? messages
                                    : []
                            );
                    }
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
                provider,
                Clock,
                Activity.Object,
                Logger
            )
            {
                ConnectionPollInterval = TimeSpan.FromMilliseconds(5),
                RulesRetryInitialDelay = TimeSpan.FromMilliseconds(5),
                RulesRetryMaxDelay = TimeSpan.FromMilliseconds(20),
            };
        }

        public Mock<IDiscordGatewayService> Gateway { get; } = new();

        public Mock<IBusinessActivityLogger> Activity { get; } = new();

        public RecordingLogger<DiscordLinkRuleReplacer> Logger { get; } = new();

        public DiscordLinkRuleReplacer Replacer { get; }

        public ManualTimeProvider Clock { get; } = new() { UtcNow = Now };

        public Dictionary<ulong, IReadOnlyList<DiscordHistoryMessage>> MessagesByChannel { get; } =
        [];

        public IReadOnlyList<DiscordChannelOption> GuildChannels { get; set; } = [];

        public bool IsConnected { get; set; } = true;

        public bool ListChannelsFailure { get; set; }

        public bool HasOwnReply { get; set; }

        public bool HasOwnReplyFailure { get; set; }

        public ulong? ChannelFailure { get; set; }

        public string ChannelFailureMessage { get; set; } = "boom";

        public bool UnavailableOnce { get; set; }

        public int GetMessagesCalls => Volatile.Read(ref _getMessagesCalls);

        public bool HasWaitingForConnectionLog =>
            Logger.Entries.Any(entry =>
                entry.Message.Contains("ожидает подключения Discord", StringComparison.Ordinal)
            );

        private int _getMessagesCalls;
        private int _unavailableThrown;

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

    private sealed class StubLinkRuleProvider : ILinkRuleProvider
    {
        private readonly Queue<LinkRulesView?> _responses;
        private readonly LinkRulesView? _fallback;

        private StubLinkRuleProvider(IEnumerable<LinkRulesView?> responses, LinkRulesView? fallback)
        {
            _responses = new Queue<LinkRulesView?>(responses);
            _fallback = fallback;
        }

        public StubLinkRuleProvider(LinkRulesView view)
            : this([], view) { }

        public int LoadAttempts { get; private set; }

        public Action<int>? OnAttempt { get; set; }

        public static StubLinkRuleProvider Unavailable() => new([], null);

        public static StubLinkRuleProvider Sequence(params LinkRulesView?[] responses) =>
            new(responses, responses.LastOrDefault());

        public Task<LinkRulesView> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_fallback ?? LinkRulesView.Empty);

        public Task<LinkRulesView?> TryLoadAsync(CancellationToken cancellationToken = default)
        {
            LoadAttempts++;
            var result = _responses.Count > 0 ? _responses.Dequeue() : _fallback;
            OnAttempt?.Invoke(LoadAttempts);
            return Task.FromResult(result);
        }
    }
}
