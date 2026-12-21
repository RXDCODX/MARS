using static MARS.Shared.Constants.Settings.LinkRuleGlobalStateConstants;

namespace MARS.Settings.Domain;

/// <summary>
/// Общий выключатель правил: одна строка на сервис.
/// </summary>
public sealed class LinkRuleGlobalState
{
    public int Id { get; set; } = SingletonId;

    public bool IsEnabled { get; set; } = true;

    public DateTime UpdatedAtUtc { get; set; }
}
