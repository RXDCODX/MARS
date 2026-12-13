namespace MARS.Shared.Kernel.Text;

/// <summary>Контекст сообщения, который движок не может получить сам.</summary>
public sealed record LinkRuleContext(
    string ChatId,
    bool IsAuthorBot,
    IReadOnlyDictionary<string, string?> Variables
);
