namespace MARS.Telegram.Application.Models;

/// <summary>Результат предпросмотра правила: что бот опубликует.</summary>
public sealed record LinkRulePreviewDto(IReadOnlyList<string> Links, bool Changed);
