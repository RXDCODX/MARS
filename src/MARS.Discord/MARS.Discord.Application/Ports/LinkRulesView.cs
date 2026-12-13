using MARS.Shared.Kernel.Text;

namespace MARS.Discord.Application.Ports;

/// <summary>Правила замены ссылок в том виде, в котором их видит Discord.</summary>
public sealed record LinkRulesView(bool MasterEnabled, IReadOnlyList<LinkRuleDefinition> Rules)
{
    /// <summary>Снимок «правил нет».</summary>
    public static LinkRulesView Empty { get; } = new(false, Array.Empty<LinkRuleDefinition>());
}
