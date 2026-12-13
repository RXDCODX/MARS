namespace MARS.Settings.Models;

/// <summary>Результат проверки: ошибки показываются в панели списком.</summary>
public sealed record ValidateRuleResult(bool IsValid, IReadOnlyList<string> Errors);
