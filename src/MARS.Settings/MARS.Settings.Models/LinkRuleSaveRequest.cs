namespace MARS.Settings.Models;

/// <summary>Тело создания и изменения правила.</summary>
public sealed record LinkRuleSaveRequest(
    string? Name,
    int Order,
    bool IsEnabled,
    string? Pattern,
    string? Replacement,
    string? Action,
    IReadOnlyList<string>? Platforms,
    string? ChatScope,
    bool IgnoreBots,
    IReadOnlyList<LinkRuleChatRefDto>? Chats
);
