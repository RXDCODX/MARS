namespace MARS.Shared.Kernel.Text;

/// <summary>
/// Чат в привязке правила. <paramref name="ExternalId"/> — идентификатор
/// платформы как есть, сравнение ordinal.
/// </summary>
public sealed record LinkRuleChatRef(LinkRulePlatform Platform, string ExternalId, string Title);
