using MARS.Settings.Domain;

namespace MARS.Settings.Application;

/// <summary>Результат проверки шаблона и замены до сохранения правила.</summary>
public sealed record LinkRuleValidation(bool IsValid, IReadOnlyList<string> Errors);
