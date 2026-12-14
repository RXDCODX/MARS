namespace MARS.Settings.Models;

/// <summary>
/// Правило в REST-контракте. Перечисления — строками: клиент панели сравнивает
/// их по имени, а не по числу.
/// </summary>
public sealed record LinkRuleDto(
    Guid Id,
    string Name,
    int Order,
    bool IsEnabled,
    string Pattern,
    string Replacement,
    string Action,
    IReadOnlyList<string> Platforms,
    string ChatScope,
    bool IgnoreBots,
    IReadOnlyList<LinkRuleChatRefDto> Chats
);
