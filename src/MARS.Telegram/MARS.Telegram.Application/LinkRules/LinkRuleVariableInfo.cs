namespace MARS.Telegram.Application.LinkRules;

/// <summary>
/// Переменная шаблона замены: как она называется в правиле, что означает и
/// какое значение подставлять в предпросмотре.
/// </summary>
public sealed record LinkRuleVariableInfo(string Name, string Description, string Example);
