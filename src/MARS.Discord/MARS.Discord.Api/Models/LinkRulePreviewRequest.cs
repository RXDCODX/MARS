namespace MARS.Discord.Api.Models;

/// <summary>Запрос предпросмотра шаблона замены на примере текста.</summary>
public sealed record LinkRulePreviewRequest(string Pattern, string Replacement, string Text);
