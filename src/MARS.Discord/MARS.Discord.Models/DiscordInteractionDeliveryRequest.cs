namespace MARS.Discord.Models;

/// <summary>Запрос на доставку ответа команды в interaction Discord.</summary>
public sealed class DiscordInteractionDeliveryRequest
{
    public string CorrelationId { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public List<DiscordInteractionDeliveryAttachment> Attachments { get; set; } = [];
}
