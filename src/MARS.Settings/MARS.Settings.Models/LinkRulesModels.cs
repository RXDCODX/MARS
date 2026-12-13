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

/// <summary>Чат правила в REST-контракте.</summary>
public sealed record LinkRuleChatRefDto(string Platform, string ExternalId, string Title);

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

/// <summary>Правила и общий выключатель.</summary>
public sealed record LinkRulesSnapshotDto(bool MasterEnabled, IReadOnlyList<LinkRuleDto> Rules);

/// <summary>Тело переключения общего выключателя.</summary>
public sealed record SetMasterEnabledRequest(bool Enabled);

/// <summary>Тело проверки шаблона до сохранения.</summary>
public sealed record ValidateRuleRequest(string? Pattern, string? Replacement);

/// <summary>Результат проверки: ошибки показываются в панели списком.</summary>
public sealed record ValidateRuleResult(bool IsValid, IReadOnlyList<string> Errors);
