using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Domain;

/// <summary>
/// Правило замены ссылки. <see cref="Platforms"/> — битовая маска
/// <see cref="LinkRulePlatform"/>.
/// </summary>
public sealed class LinkRule
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Порядок применения: меньшее значение — раньше.</summary>
    public int Order { get; set; }

    public bool IsEnabled { get; set; }

    public string Pattern { get; set; } = string.Empty;

    public string Replacement { get; set; } = string.Empty;

    public LinkRuleAction Action { get; set; }

    public LinkRulePlatform Platforms { get; set; }

    public LinkRuleChatScope ChatScope { get; set; }

    public bool IgnoreBots { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public List<LinkRuleChat> Chats { get; set; } = [];
}
