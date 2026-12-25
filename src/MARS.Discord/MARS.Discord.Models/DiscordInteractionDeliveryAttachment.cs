namespace MARS.Discord.Models;

/// <summary>Вложение follow-up сообщения interaction Discord.</summary>
public sealed class DiscordInteractionDeliveryAttachment
{
    public string Url { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string MimeType { get; set; } = string.Empty;

    public string Caption { get; set; } = string.Empty;

    public int MediaKind { get; set; }
}
