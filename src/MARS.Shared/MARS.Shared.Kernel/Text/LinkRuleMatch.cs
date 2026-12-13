namespace MARS.Shared.Kernel.Text;

/// <summary>Результат срабатывания одного правила.</summary>
public sealed record LinkRuleMatch(
    Guid RuleId,
    int Order,
    LinkRuleAction Action,
    IReadOnlyList<string> Links
);
