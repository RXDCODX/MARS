namespace MARS.Discord.Application.Models;

/// <summary>Итог попытки доставить ответ команды в interaction Discord.</summary>
public enum DiscordInteractionDeliveryStatus
{
    Delivered,
    NotFound,
    Failed,
}
