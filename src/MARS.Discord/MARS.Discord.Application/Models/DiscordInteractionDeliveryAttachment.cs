namespace MARS.Discord.Application.Models;

/// <summary>Вложение, которое нужно отправить follow-up сообщением interaction.</summary>
public sealed record DiscordInteractionDeliveryAttachment(
    string Url,
    string FileName,
    string MimeType,
    string Caption,
    int MediaKind
);
