namespace MARS.Settings.Models;

/// <summary>Правила и общий выключатель.</summary>
public sealed record LinkRulesSnapshotDto(bool MasterEnabled, IReadOnlyList<LinkRuleDto> Rules);
