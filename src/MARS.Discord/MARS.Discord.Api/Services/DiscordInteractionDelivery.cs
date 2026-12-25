using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Observability;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using static MARS.Shared.Constants.Discord.DiscordInteractionConstants;

namespace MARS.Discord.Api.Services;

/// <summary>
/// Доставляет ответ команды внутрь отсроченного interaction: текст становится
/// содержимым исходного ответа, вложения уходят follow-up сообщениями. При
/// отсутствии записи или ошибке возвращает статус, по которому MARS.Commands
/// повторит доставку обычным сообщением в канал.
/// </summary>
public sealed class DiscordInteractionDelivery(
    IDiscordInteractionRegistry interactionRegistry,
    IMediaArtifactDownloader mediaArtifactDownloader,
    ILogger<DiscordInteractionDelivery> logger
) : IDiscordInteractionDelivery
{
    public async Task<DiscordInteractionDeliveryStatus> DeliverAsync(
        string correlationId,
        string? text,
        IReadOnlyList<DiscordInteractionDeliveryAttachment> attachments,
        CancellationToken cancellationToken
    )
    {
        if (!interactionRegistry.TryGet(correlationId, out var session) || session is null)
        {
            return DiscordInteractionDeliveryStatus.NotFound;
        }

        var items = attachments ?? Array.Empty<DiscordInteractionDeliveryAttachment>();
        var responseText = string.IsNullOrWhiteSpace(text) ? DefaultResponseText : text.Trim();

        try
        {
            await session.EditOriginalResponseAsync(responseText, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Не удалось отредактировать исходный ответ interaction {CorrelationId}: {Error}",
                correlationId,
                DiscordLogSanitizer.Describe(exception)
            );

            return DiscordInteractionDeliveryStatus.Failed;
        }

        foreach (var attachment in items)
        {
            try
            {
                await using var stream = await mediaArtifactDownloader.DownloadAsync(
                    attachment.Url,
                    MaxArtifactBytes,
                    cancellationToken
                );
                await session.CreateFollowupFileAsync(
                    stream,
                    string.IsNullOrWhiteSpace(attachment.FileName) ? "file" : attachment.FileName,
                    string.IsNullOrWhiteSpace(attachment.Caption)
                        ? null
                        : attachment.Caption.Trim(),
                    cancellationToken
                );
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    "Не удалось доставить вложение interaction {CorrelationId}: {Error}",
                    correlationId,
                    DiscordLogSanitizer.Describe(exception)
                );

                return DiscordInteractionDeliveryStatus.Failed;
            }
        }

        return DiscordInteractionDeliveryStatus.Delivered;
    }
}
