namespace MARS.Settings.Models;

/// <summary>Тело проверки шаблона до сохранения.</summary>
public sealed record ValidateRuleRequest(string? Pattern, string? Replacement);
