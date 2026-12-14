using System;
using System.Collections.Generic;
using System.Linq;
using MARS.Shared.Kernel.Text;

namespace MARS.Shared.Tests.Text;

/// <summary>
/// Общий движок правил замены ссылок. Тесты фиксируют контракт, на котором
/// держатся оба сервиса: Telegram и Discord не должны разойтись в поведении.
/// </summary>
public class LinkRuleEngineTests
{
    private static readonly Guid FirstId = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid SecondId = new("00000000-0000-0000-0000-000000000002");

    [Fact]
    public void RulesAreAppliedInOrder()
    {
        var late = Rule("b\\.com", "b2.com", order: 20, id: SecondId);
        var early = Rule("a\\.com", "a2.com", order: 10, id: FirstId);

        var result = Evaluate("a.com b.com", new[] { late, early });

        Assert.Equal(new[] { FirstId, SecondId }, result.Select(match => match.RuleId));
    }

    [Fact]
    public void RulesWithEqualOrderAreSortedById()
    {
        var second = Rule("b\\.com", "b2.com", order: 5, id: SecondId);
        var first = Rule("a\\.com", "a2.com", order: 5, id: FirstId);

        var result = Evaluate("a.com b.com", new[] { second, first });

        Assert.Equal(new[] { FirstId, SecondId }, result.Select(match => match.RuleId));
    }

    [Fact]
    public void DisabledRuleIsIgnored()
    {
        var rule = Rule("twitter\\.com", "x.com", enabled: false);

        Assert.Empty(Evaluate("twitter.com", [rule]));
    }

    [Fact]
    public void RuleOfAnotherPlatformIsIgnored()
    {
        var rule = Rule("twitter\\.com", "x.com", platforms: LinkRulePlatform.Telegram);

        Assert.Empty(Evaluate("twitter.com", [rule], LinkRulePlatform.Discord));
        Assert.Single(Evaluate("twitter.com", [rule], LinkRulePlatform.Telegram));
    }

    [Fact]
    public void RuleEnabledForBothPlatformsAppliesToEach()
    {
        var rule = Rule(
            "twitter\\.com",
            "x.com",
            platforms: LinkRulePlatform.Telegram | LinkRulePlatform.Discord
        );

        Assert.Single(Evaluate("twitter.com", [rule], LinkRulePlatform.Telegram));
        Assert.Single(Evaluate("twitter.com", [rule], LinkRulePlatform.Discord));
    }

    [Fact]
    public void AllScopeAppliesToEveryChat()
    {
        var rule = Rule("twitter\\.com", "x.com", scope: LinkRuleChatScope.All);

        Assert.Single(Evaluate("twitter.com", [rule], chatId: "какой-угодно"));
    }

    [Fact]
    public void WhitelistAppliesOnlyToListedChatOfTheSamePlatform()
    {
        var rule = Rule(
            "twitter\\.com",
            "x.com",
            scope: LinkRuleChatScope.Whitelist,
            chats:
            [
                new LinkRuleChatRef(LinkRulePlatform.Telegram, "tg-1", "Телеграм"),
                new LinkRuleChatRef(LinkRulePlatform.Discord, "dc-1", "Дискорд"),
            ]
        );

        Assert.Single(Evaluate("twitter.com", [rule], chatId: "tg-1"));
        Assert.Empty(Evaluate("twitter.com", [rule], chatId: "dc-1"));
        Assert.Empty(Evaluate("twitter.com", [rule], chatId: "tg-2"));
        // ExternalId сравнивается ordinal: регистр — это другой чат.
        Assert.Empty(Evaluate("twitter.com", [rule], chatId: "TG-1"));
    }

    [Fact]
    public void BlacklistAppliesEverywhereExceptListedChats()
    {
        var rule = Rule(
            "twitter\\.com",
            "x.com",
            scope: LinkRuleChatScope.Blacklist,
            chats: [new LinkRuleChatRef(LinkRulePlatform.Telegram, "tg-1", "Телеграм")]
        );

        Assert.Empty(Evaluate("twitter.com", [rule], chatId: "tg-1"));
        Assert.Single(Evaluate("twitter.com", [rule], chatId: "tg-2"));
    }

    [Fact]
    public void BotAuthorIsSkippedForRulesThatIgnoreBots()
    {
        var rule = Rule("twitter\\.com", "x.com", ignoreBots: true);

        Assert.Empty(Evaluate("twitter.com", [rule], isBot: true));
        Assert.Single(Evaluate("twitter.com", [rule], isBot: false));
    }

    [Fact]
    public void BotAuthorIsAllowedForRulesThatDoNotIgnoreBots()
    {
        var rule = Rule("twitter\\.com", "x.com", ignoreBots: false);

        Assert.Single(Evaluate("twitter.com", [rule], isBot: true));
    }

    [Fact]
    public void VariablesAreSubstitutedAndGroupReferencesAreExpanded()
    {
        var rule = Rule(
            "https://twitter\\.com/(\\w+)",
            "https://x.com/$1?source={source}",
            platforms: LinkRulePlatform.Discord
        );
        var context = Context(variables: new Dictionary<string, string?> { ["source"] = "чат" });

        var result = Evaluate(
            "https://twitter.com/vasya",
            [rule],
            LinkRulePlatform.Discord,
            context: context
        );

        Assert.Equal("https://x.com/vasya?source=чат", Assert.Single(result[0].Links));
    }

    /// <summary>
    /// Текст, захваченный группой, вставляется как есть: иначе автор сообщения
    /// мог бы «вписать» в опубликованную ссылку <c>{chatId}</c> и подставить
    /// значение, которого в замене не было.
    /// </summary>
    [Fact]
    public void CapturedGroupIsInsertedWithoutVariableSubstitution()
    {
        var rule = Rule("https://x\\.com/(.+)$", "https://fixupx.com/$1");
        var context = Context(variables: new Dictionary<string, string?> { ["userId"] = "42" });

        var result = Evaluate("https://x.com/{userId}", [rule], context: context);

        Assert.Equal("https://fixupx.com/{userId}", Assert.Single(result[0].Links));
    }

    [Fact]
    public void VariableValueContainingGroupReferenceStaysLiteral()
    {
        var rule = Rule("twitter\\.com", "https://x.com/{chatTitle}");
        var context = Context(variables: new Dictionary<string, string?> { ["chatTitle"] = "$1" });

        var result = Evaluate("twitter.com", [rule], context: context);

        Assert.Equal("https://x.com/$1", Assert.Single(result[0].Links));
    }

    [Fact]
    public void DoubleBracesProduceLiteralBraces()
    {
        var rule = Rule("twitter", "{{twitter}}");
        var context = Context(
            variables: new Dictionary<string, string?> { ["twitter"] = "ignored" }
        );

        var result = Evaluate("twitter", [rule], context: context);

        Assert.Equal("{twitter}", Assert.Single(result[0].Links));
    }

    [Fact]
    public void MissingVariableSkipsTheWholeRule()
    {
        var broken = Rule("twitter", "https://x.com/{user}", order: 1, id: FirstId);
        var working = Rule("twitter", "https://x.com/fixed", order: 2, id: SecondId);

        var result = Evaluate("twitter", [broken, working]);

        Assert.Equal(SecondId, Assert.Single(result).RuleId);
        Assert.Equal("https://x.com/fixed", Assert.Single(result[0].Links));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EmptyVariableValueSkipsTheWholeRule(string? value)
    {
        var rule = Rule("twitter", "https://x.com/{user}");
        var context = Context(variables: new Dictionary<string, string?> { ["user"] = value });

        Assert.Empty(Evaluate("twitter", [rule], context: context));
    }

    [Fact]
    public void RepeatedLinksAreDeduplicated()
    {
        var rule = Rule("https://twitter\\.com/\\w+", "https://x.com/vasya");

        var result = Evaluate("https://twitter.com/vasya и https://twitter.com/vasya", [rule]);

        Assert.Equal("https://x.com/vasya", Assert.Single(result[0].Links));
    }

    [Fact]
    public void UnchangedReplacementProducesNoMatch()
    {
        var rule = Rule("twitter", "twitter");

        Assert.Empty(Evaluate("twitter", [rule]));
    }

    [Fact]
    public void ChainKeepsOnlyTheFinalValue()
    {
        var toX = Rule("twitter\\.com", "x.com", order: 1, id: FirstId);
        var toFixupx = Rule("x\\.com", "fixupx.com", order: 2, id: SecondId);

        var result = Evaluate("https://twitter.com/user", [toX, toFixupx]);

        var match = Assert.Single(result);
        Assert.Equal(SecondId, match.RuleId);
        Assert.Equal("fixupx.com", Assert.Single(match.Links));
    }

    [Fact]
    public void ChainKeepsBothValuesWhenLaterRuleDoesNotChangeThem()
    {
        var first = Rule("twitter\\.com", "x.com", order: 1, id: FirstId);
        var second = Rule("youtube\\.com", "youtu.be", order: 2, id: SecondId);

        var result = Evaluate("twitter.com youtube.com", [first, second]);

        Assert.Equal(new[] { FirstId, SecondId }, result.Select(match => match.RuleId));
    }

    [Fact]
    public void InvalidPatternSkipsOnlyThatRule()
    {
        var broken = Rule("(", "x", order: 1, id: FirstId);
        var working = Rule("twitter\\.com", "x.com", order: 2, id: SecondId);

        var result = Evaluate("twitter.com", [broken, working]);

        Assert.Equal(SecondId, Assert.Single(result).RuleId);
    }

    [Fact]
    public void CatastrophicPatternTimesOutWithoutThrowing()
    {
        var rule = Rule("(a+)+$", "x");
        var text = new string('a', 64) + "!";

        var result = Evaluate(text, [rule]);

        Assert.Empty(result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EmptyTextProducesNoMatches(string? text)
    {
        var rule = Rule("twitter\\.com", "x.com");

        Assert.Empty(Evaluate(text, [rule]));
    }

    [Fact]
    public void LongTextIsScanned()
    {
        var rule = Rule("https://twitter\\.com/\\w+", "https://x.com/vasya");
        var text = string.Concat(Enumerable.Repeat("слово ", 20_000)) + "https://twitter.com/vasya";

        var result = Evaluate(text, [rule]);

        Assert.Equal("https://x.com/vasya", Assert.Single(result[0].Links));
    }

    [Fact]
    public void OrderAndLinksPreserveTextOrder()
    {
        var rule = Rule("https://twitter\\.com/(\\w+)", "https://x.com/$1");

        var result = Evaluate("https://twitter.com/first https://twitter.com/second", [rule]);

        Assert.Equal(new[] { "https://x.com/first", "https://x.com/second" }, result[0].Links);
    }

    [Fact]
    public void MatchCarriesRuleActionAndOrder()
    {
        var rule = Rule(
            "twitter\\.com",
            "x.com",
            order: 42,
            id: FirstId,
            action: LinkRuleAction.DeleteAndPost
        );

        var match = Assert.Single(Evaluate("twitter.com", [rule]));

        Assert.Equal(FirstId, match.RuleId);
        Assert.Equal(42, match.Order);
        Assert.Equal(LinkRuleAction.DeleteAndPost, match.Action);
    }

    [Fact]
    public void ValidatePatternAcceptsValidExpression()
    {
        Assert.Null(LinkRuleEngine.ValidatePattern("^https?://twitter\\.com/\\w+$"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("(")]
    [InlineData("[a-")]
    public void ValidatePatternRejectsInvalidExpression(string? pattern)
    {
        var error = LinkRuleEngine.ValidatePattern(pattern);

        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void ValidateReplacementAcceptsPlatformVariablesAndEscapedBraces()
    {
        Assert.Null(LinkRuleEngine.ValidateReplacement("https://x.com/{chatId}/{{literal}}/$1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://x.com/{chatId")]
    [InlineData("https://x.com/{}")]
    public void ValidateReplacementRejectsEmptyUnpairedOrNamelessBraces(string? replacement)
    {
        var error = LinkRuleEngine.ValidateReplacement(replacement);

        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void FindUnknownVariablesIgnoresKnownAndEscapedBraces()
    {
        var unknown = LinkRuleEngine.FindUnknownVariables(
            "{known}/{unknown}/{{literal}}/{unknown}",
            new[] { "known" }
        );

        Assert.Equal(new[] { "unknown" }, unknown);
    }

    [Fact]
    public void FindUnknownVariablesReturnsEmptyWhenNothingIsUsed()
    {
        Assert.Empty(LinkRuleEngine.FindUnknownVariables("https://x.com", []));
    }

    [Fact]
    public void ApplyVariablesSubstitutesKnownValues()
    {
        var result = LinkRuleEngine.ApplyVariables(
            "https://x.com/{user}",
            new Dictionary<string, string?> { ["user"] = "vasya" }
        );

        Assert.Equal("https://x.com/vasya", result);
    }

    [Fact]
    public void ApplyVariablesReturnsNullForMissingValue()
    {
        Assert.Null(
            LinkRuleEngine.ApplyVariables(
                "https://x.com/{user}",
                new Dictionary<string, string?> { ["user"] = null }
            )
        );
        Assert.Null(
            LinkRuleEngine.ApplyVariables("https://x.com/{user}", new Dictionary<string, string?>())
        );
    }

    [Fact]
    public void ApplyVariablesKeepsEscapedAndUnclosedBraces()
    {
        Assert.Equal(
            "{user} {literal",
            LinkRuleEngine.ApplyVariables(
                "{{user}} {literal",
                new Dictionary<string, string?> { ["user"] = "vasya" }
            )
        );
    }

    private static IReadOnlyList<LinkRuleMatch> Evaluate(
        string? text,
        IReadOnlyList<LinkRuleDefinition> rules,
        LinkRulePlatform platform = LinkRulePlatform.Telegram,
        string chatId = "chat-1",
        bool isBot = false,
        LinkRuleContext? context = null
    ) => LinkRuleEngine.Evaluate(text, rules, platform, context ?? Context(chatId, isBot));

    private static LinkRuleContext Context(
        string chatId = "chat-1",
        bool isBot = false,
        IReadOnlyDictionary<string, string?>? variables = null
    ) => new(chatId, isBot, variables ?? new Dictionary<string, string?>());

    private static LinkRuleDefinition Rule(
        string pattern,
        string replacement,
        int order = 0,
        Guid? id = null,
        bool enabled = true,
        LinkRuleAction action = LinkRuleAction.Reply,
        LinkRulePlatform platforms = LinkRulePlatform.Telegram,
        LinkRuleChatScope scope = LinkRuleChatScope.All,
        bool ignoreBots = false,
        IReadOnlyList<LinkRuleChatRef>? chats = null
    ) =>
        new(
            id ?? Guid.NewGuid(),
            order,
            enabled,
            pattern,
            replacement,
            action,
            platforms,
            scope,
            ignoreBots,
            chats ?? []
        );
}
