using MARS.Settings.Domain;
using MARS.Shared.Kernel.Text;
using Microsoft.EntityFrameworkCore;

namespace MARS.Settings.Tests.Services;

/// <summary>
/// Семена миграции <c>SeedLinkRewriteRules</c> проверяются через реальную
/// PostgreSQL и общий движок: правила должны работать на Discord ровно так,
/// как их ждёт бот.
/// </summary>
public sealed class LinkRuleSeedMigrationTests : IDisposable
{
    private const string AuthorId = "252845192107786240";
    private const string AuthorMention = $"<@{AuthorId}>";

    private static readonly DateTime SeededAt = new(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc);

    private readonly SettingsTestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task MigrationSeedsThreeDiscordRulesWithoutChats()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = await _factory.CreateDbContextAsync(ct);

        Assert.Contains(
            await context.Database.GetAppliedMigrationsAsync(ct),
            migration => migration.EndsWith("_SeedLinkRewriteRules", StringComparison.Ordinal)
        );

        var rules = await context
            .LinkRules.AsNoTracking()
            .Include(rule => rule.Chats)
            .OrderBy(rule => rule.Order)
            .ToListAsync(ct);

        Assert.Equal(3, rules.Count);
        Assert.Equal(3, rules.Select(rule => rule.Id).Distinct().Count());
        Assert.Equal([10, 20, 30], rules.Select(rule => rule.Order));
        Assert.Equal(
            ["Twitter → FixupX", "TikTok → Tnktok", "Instagram → OGInstagram"],
            rules.Select(rule => rule.Name)
        );
        Assert.All(
            rules,
            rule =>
            {
                Assert.True(rule.IsEnabled);
                Assert.Equal(LinkRulePlatform.Discord, rule.Platforms);
                Assert.Equal(LinkRuleChatScope.All, rule.ChatScope);
                Assert.Equal(LinkRuleAction.DeleteAndPost, rule.Action);
                Assert.True(rule.IgnoreBots);
                Assert.Equal(SeededAt, rule.CreatedAtUtc);
                Assert.Equal(SeededAt, rule.UpdatedAtUtc);
                Assert.Empty(rule.Chats);
            }
        );
        Assert.Empty(await context.LinkRuleChats.ToListAsync(ct));
    }

    [Theory]
    [InlineData(
        "https://x.com/RainCat_/status/2130557893489705020",
        "https://fixupx.com/RainCat_/status/2130557893489705020"
    )]
    [InlineData(
        "https://x.com/RainCat_/status/2130557893489705020?s=20",
        "https://fixupx.com/RainCat_/status/2130557893489705020"
    )]
    [InlineData(
        "https://twitter.com/RainCat_/status/2130557893489705020",
        "https://fixupx.com/RainCat_/status/2130557893489705020"
    )]
    [InlineData(
        "https://www.x.com/RainCat_/status/2130557893489705020",
        "https://fixupx.com/RainCat_/status/2130557893489705020"
    )]
    [InlineData(
        "https://mobile.twitter.com/RainCat_/status/2130557893489705020",
        "https://fixupx.com/RainCat_/status/2130557893489705020"
    )]
    [InlineData(
        "https://m.twitter.com/RainCat_/status/2130557893489705020",
        "https://fixupx.com/RainCat_/status/2130557893489705020"
    )]
    public async Task TwitterRuleRewritesToFixupX(string input, string expectedLink)
    {
        var result = await EvaluateSingleAsync(input);

        Assert.Equal($"{AuthorMention} : [Twitter]({expectedLink})", result);
    }

    [Fact]
    public async Task TwitterRuleKeepsTextAroundLink()
    {
        var result = await EvaluateSingleAsync(
            "смотри https://x.com/RainCat_/status/2130557893489705020?s=20 вот"
        );

        Assert.Equal(
            $"{AuthorMention} : смотри [Twitter](https://fixupx.com/RainCat_/status/2130557893489705020) вот",
            result
        );
    }

    [Theory]
    [InlineData(
        "https://vt.tiktok.com/ZSGLhmxxD/?fx=1796887762",
        "https://vt.tnktok.com/ZSGLhmxxD/?fx=1796887762"
    )]
    [InlineData(
        "<@252845192107786240> https://vt.tiktok.com/ZSsqtPHcL/",
        "https://vt.tnktok.com/ZSsqtPHcL/"
    )]
    [InlineData(
        "https://www.tiktok.com/@baxcode404/video/7715088289862126881?is_from_webapp=1&fx=1796350477",
        "https://www.tnktok.com/@baxcode404/video/7715088289862126881?is_from_webapp=1&fx=1796350477"
    )]
    public async Task TikTokRuleRewritesHostAndKeepsPathAndQuery(string input, string expectedLink)
    {
        var result = await EvaluateSingleAsync(input);

        var prefix = input.StartsWith("<@252845192107786240>", StringComparison.Ordinal)
            ? $"<@252845192107786240> "
            : string.Empty;

        Assert.Equal($"{AuthorMention} : {prefix}[Tiktok]({expectedLink})", result);
    }

    [Fact]
    public async Task TikTokRuleKeepsTextAfterLink()
    {
        var result = await EvaluateSingleAsync("https://vt.tiktok.com/ZSsqtPHcL/ смотри");

        Assert.Equal(
            $"{AuthorMention} : [Tiktok](https://vt.tnktok.com/ZSsqtPHcL/) смотри",
            result
        );
    }

    [Theory]
    [InlineData(
        "https://www.instagram.com/reel/DfzDYqdAmJz/?igsh=xyz",
        "https://g.oginstagram.com/reel/DfzDYqdAmJz/"
    )]
    [InlineData(
        "https://www.instagram.com/p/ABC123/?igsh=xyz",
        "https://g.oginstagram.com/p/ABC123/"
    )]
    [InlineData(
        "https://www.instagram.com/reels/ABC_12/?igsh=xyz",
        "https://g.oginstagram.com/reels/ABC_12/"
    )]
    [InlineData(
        "https://www.instagram.com/tv/XYZ-9/?igsh=xyz",
        "https://g.oginstagram.com/tv/XYZ-9/"
    )]
    [InlineData("https://instagr.am/tv/XYZ-9?igsh=xyz", "https://g.oginstagram.com/tv/XYZ-9")]
    [InlineData(
        "https://mobile.instagram.com/p/ABC123/?igsh=xyz",
        "https://g.oginstagram.com/p/ABC123/"
    )]
    public async Task InstagramRuleRewritesToOgInstagramAndDropsQuery(
        string input,
        string expectedLink
    )
    {
        var result = await EvaluateSingleAsync(input);

        Assert.Equal($"{AuthorMention} : [Instagram]({expectedLink})", result);
    }

    [Fact]
    public async Task InstagramRuleKeepsTextAroundLink()
    {
        var result = await EvaluateSingleAsync(
            "смотри https://www.instagram.com/reel/DfzDYqdAmJz/?igsh=xyz пока"
        );

        Assert.Equal(
            $"{AuthorMention} : смотри [Instagram](https://g.oginstagram.com/reel/DfzDYqdAmJz/) пока",
            result
        );
    }

    [Theory]
    [InlineData(
        "https://x.com/RainCat_/status/123 и https://vt.tiktok.com/ABC/",
        "[Twitter](https://fixupx.com/RainCat_/status/123) и [Tiktok](https://vt.tnktok.com/ABC/)"
    )]
    [InlineData(
        "https://vt.tiktok.com/ABC/ и https://x.com/RainCat_/status/123",
        "[Tiktok](https://vt.tnktok.com/ABC/) и [Twitter](https://fixupx.com/RainCat_/status/123)"
    )]
    [InlineData(
        "https://x.com/RainCat_/status/123 https://vt.tiktok.com/ABC/ https://www.instagram.com/reel/DfzDYqdAmJz/?igsh=xyz",
        "[Twitter](https://fixupx.com/RainCat_/status/123) [Tiktok](https://vt.tnktok.com/ABC/) [Instagram](https://g.oginstagram.com/reel/DfzDYqdAmJz/)"
    )]
    [InlineData(
        "https://www.instagram.com/reel/DfzDYqdAmJz/?igsh=xyz https://vt.tiktok.com/ABC/ https://x.com/RainCat_/status/123",
        "[Instagram](https://g.oginstagram.com/reel/DfzDYqdAmJz/) [Tiktok](https://vt.tnktok.com/ABC/) [Twitter](https://fixupx.com/RainCat_/status/123)"
    )]
    public async Task MixedPlatformMessageGetsSingleMention(string input, string expectedBody)
    {
        var result = await EvaluateSingleAsync(input);

        Assert.Equal($"{AuthorMention} : {expectedBody}", result);
    }

    [Theory]
    [InlineData("https://notx.com/RainCat_/status/123")]
    [InlineData("https://x.com.evil.com/RainCat_/status/123")]
    [InlineData("https://nottiktok.com/ABC/")]
    [InlineData("https://instagram.com.evil.com/reel/DfzDYqdAmJz/")]
    public async Task HostSpoofingIsNotRewritten(string input)
    {
        var matches = await EvaluateAsync(input);

        Assert.Empty(matches);
    }

    [Theory]
    [InlineData(
        "https://x.com/RainCat_/status/123.",
        "[Twitter](https://fixupx.com/RainCat_/status/123)."
    )]
    [InlineData(
        "(https://x.com/RainCat_/status/123)",
        "([Twitter](https://fixupx.com/RainCat_/status/123))"
    )]
    public async Task TwitterRulePreservesTrailingPunctuationAndParentheses(
        string input,
        string expectedBody
    )
    {
        var result = await EvaluateSingleAsync(input);

        Assert.Equal($"{AuthorMention} : {expectedBody}", result);
    }

    [Theory]
    [InlineData(
        "(https://vt.tiktok.com/ZSGLhmxxD/?fx=1796887762)",
        "([Tiktok](https://vt.tnktok.com/ZSGLhmxxD/?fx=1796887762))"
    )]
    public async Task TikTokRulePreservesClosingParenthesis(string input, string expectedBody)
    {
        var result = await EvaluateSingleAsync(input);

        Assert.Equal($"{AuthorMention} : {expectedBody}", result);
    }

    [Theory]
    [InlineData(
        "https://www.instagram.com/reel/DfzDYqdAmJz/.",
        "[Instagram](https://g.oginstagram.com/reel/DfzDYqdAmJz/)."
    )]
    [InlineData(
        "(https://www.instagram.com/reel/DfzDYqdAmJz/?igsh=xyz)",
        "([Instagram](https://g.oginstagram.com/reel/DfzDYqdAmJz/))"
    )]
    public async Task InstagramRulePreservesTrailingPunctuationAndParentheses(
        string input,
        string expectedBody
    )
    {
        var result = await EvaluateSingleAsync(input);

        Assert.Equal($"{AuthorMention} : {expectedBody}", result);
    }

    private async Task<string> EvaluateSingleAsync(string text)
    {
        var matches = await EvaluateAsync(text);

        var match = Assert.Single(matches);
        return Assert.Single(match.Links);
    }

    private async Task<IReadOnlyList<LinkRuleMatch>> EvaluateAsync(string text)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = await _factory.CreateDbContextAsync(ct);

        var rules = await context
            .LinkRules.AsNoTracking()
            .Include(rule => rule.Chats)
            .OrderBy(rule => rule.Order)
            .ToListAsync(ct);

        return LinkRuleEngine.Evaluate(
            text,
            ToDefinitions(rules),
            LinkRulePlatform.Discord,
            BuildContext()
        );
    }

    private static IReadOnlyList<LinkRuleDefinition> ToDefinitions(IEnumerable<LinkRule> rules) =>
        rules
            .Select(rule => new LinkRuleDefinition(
                rule.Id,
                rule.Order,
                rule.IsEnabled,
                rule.Pattern,
                rule.Replacement,
                rule.Action,
                rule.Platforms,
                rule.ChatScope,
                rule.IgnoreBots,
                rule.Chats.Select(chat => new LinkRuleChatRef(
                        chat.Platform,
                        chat.ExternalId,
                        chat.Title
                    ))
                    .ToList()
            ))
            .ToList();

    private static LinkRuleContext BuildContext()
    {
        var channelId = "123456789012345678";
        const string messageId = "987654321098765432";

        var variables = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["chatId"] = channelId,
            ["chatTitle"] = "general",
            ["chatType"] = "guild",
            ["guildId"] = "111111111111111111",
            ["channelId"] = channelId,
            ["channelMention"] = $"<#{channelId}>",
            ["messageId"] = messageId,
            ["userId"] = AuthorId,
            ["username"] = "author",
            ["displayName"] = "Author",
            ["userMention"] = AuthorMention,
            ["messageLink"] =
                $"https://discord.com/channels/111111111111111111/{channelId}/{messageId}",
            ["replyToId"] = null,
            ["isBot"] = "false",
            ["date"] = "15.12.2026",
            ["time"] = "06:00",
        };

        return new LinkRuleContext(channelId, IsAuthorBot: false, variables);
    }
}
