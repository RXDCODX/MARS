namespace MARS.Shared.Kernel.Text;

/// <summary>
/// Правило замены ссылки в том виде, в котором его получает общий движок.
/// <paramref name="Platforms"/> — битовая маска <see cref="LinkRulePlatform"/>.
/// </summary>
public sealed record LinkRuleDefinition(
    Guid Id,
    int Order,
    bool IsEnabled,
    string Pattern,
    string Replacement,
    LinkRuleAction Action,
    LinkRulePlatform Platforms,
    LinkRuleChatScope ChatScope,
    bool IgnoreBots,
    IReadOnlyList<LinkRuleChatRef> Chats
);
