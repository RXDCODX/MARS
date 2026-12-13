using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Application;

/// <summary>Данные правила, пришедшие из REST-запроса.</summary>
public sealed record LinkRuleInput(
    string? Name,
    int Order,
    bool IsEnabled,
    string? Pattern,
    string? Replacement,
    LinkRuleAction Action,
    LinkRulePlatform Platforms,
    LinkRuleChatScope ChatScope,
    bool IgnoreBots,
    IReadOnlyList<LinkRuleChatInput> Chats
);

/// <summary>Чат в данных правила.</summary>
public sealed record LinkRuleChatInput(
    LinkRulePlatform Platform,
    string? ExternalId,
    string? Title
);
