namespace MARS.Discord.Infrastructure.Services.LinkRules;

/// <summary>Переменная шаблона замены в том виде, в котором её видит панель.</summary>
public sealed record LinkRuleVariableDescriptor(string Name, string Description, string Example);
