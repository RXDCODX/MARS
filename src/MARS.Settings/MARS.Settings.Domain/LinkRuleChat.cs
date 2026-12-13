using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Domain;

/// <summary>Чат, к которому привязано правило.</summary>
public sealed class LinkRuleChat
{
    public Guid Id { get; set; }

    public Guid RuleId { get; set; }

    public LinkRule? Rule { get; set; }

    public LinkRulePlatform Platform { get; set; }

    /// <summary>Идентификатор чата во внешней системе.</summary>
    public string ExternalId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
}
