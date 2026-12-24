using MARS.Discord.Application.Models;

namespace MARS.Discord.Application.Ports;

/// <summary>Доставляет ответ команды в interaction по correlation id.</summary>
public interface IDiscordInteractionDelivery
{
    Task<DiscordInteractionDeliveryStatus> DeliverAsync(
        string correlationId,
        string? text,
        IReadOnlyList<DiscordInteractionDeliveryAttachment> attachments,
        CancellationToken cancellationToken
    );
}
