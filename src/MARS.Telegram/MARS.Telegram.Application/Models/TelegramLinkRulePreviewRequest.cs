namespace MARS.Telegram.Application.Models;

/// <summary>Тело предпросмотра правила замены ссылок.</summary>
public sealed record TelegramLinkRulePreviewRequest(
    string? Pattern,
    string? Replacement,
    string? Text
);
