using MARS.Settings.Domain;

namespace MARS.Settings.Application;

/// <summary>Правила и общий выключатель в том виде, в котором их читают потребители.</summary>
public sealed record LinkRuleSnapshot(bool MasterEnabled, IReadOnlyList<LinkRule> Rules);
