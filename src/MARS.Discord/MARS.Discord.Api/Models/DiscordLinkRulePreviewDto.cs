namespace MARS.Discord.Api.Models;

/// <summary>Результат предпросмотра шаблона замены.</summary>
public sealed record DiscordLinkRulePreviewDto(IReadOnlyList<string> Links, bool Changed);
