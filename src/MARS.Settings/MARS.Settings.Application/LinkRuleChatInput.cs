using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Application;

/// <summary>Чат в данных правила.</summary>
public sealed record LinkRuleChatInput(
    LinkRulePlatform Platform,
    string? ExternalId,
    string? Title
);
