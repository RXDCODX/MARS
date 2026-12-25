namespace MARS.Discord.Models;

/// <summary>Итог доставки ответа команды в interaction Discord.</summary>
public enum DiscordInteractionDeliveryStatus
{
    Unspecified,
    Delivered,
    NotFound,
    Failed,
}
