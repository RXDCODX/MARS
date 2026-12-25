using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts.Twitch.Control;
using Microsoft.Extensions.Logging;
using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;

namespace MARS.Commands.Application.Services;

/// <summary>
/// Доставляет ответ команды на платформу: сначала пробует reply на исходное
/// сообщение, а если reply невозможен или отклонён платформой — отправляет
/// обычное сообщение с нативным упоминанием пользователя.
/// </summary>
public sealed class CommandResponseDelivery(
    IMarsGrpcClient grpcClient,
    Microsoft.Extensions.Logging.ILogger<CommandResponseDelivery>? logger = null
)
{
    private const int DiscordMaxLength = 1900;
    private const int TelegramMaxLength = 4096;

    public async Task SendAsync(CommandResponsePayload payload, CancellationToken cancellationToken)
    {
        if (
            payload is null
            || (
                string.IsNullOrWhiteSpace(payload.Text)
                && (payload.Attachments is null || payload.Attachments.Count == 0)
            )
        )
        {
            return;
        }

        switch (payload.Platform)
        {
            case "Twitch":
                await SendTwitchAsync(payload, cancellationToken);
                break;
            case "Discord":
                await SendDiscordAsync(payload, cancellationToken);
                break;
            case "Telegram":
                await SendTelegramAsync(payload, cancellationToken);
                break;
        }
    }

    public static bool CanReply(CommandResponsePayload payload)
    {
        return payload.Platform switch
        {
            "Twitch" => !string.IsNullOrWhiteSpace(payload.ReplyTo)
                && !string.IsNullOrWhiteSpace(payload.SourceMessageId),
            "Discord" => ulong.TryParse(payload.ReplyTo, out var channelId)
                && channelId != 0
                && long.TryParse(payload.SourceMessageId, out var messageId)
                && messageId > 0,
            "Telegram" => long.TryParse(payload.ReplyTo, out var chatId)
                && chatId != 0
                && long.TryParse(payload.SourceMessageId, out var messageId)
                && messageId > 0,
            _ => false,
        };
    }

    public static string? BuildMention(CommandResponsePayload payload)
    {
        var displayName = string.IsNullOrWhiteSpace(payload.CallerDisplayName)
            ? payload.CallerUserName
            : payload.CallerDisplayName;

        return payload.Platform switch
        {
            "Twitch" when !string.IsNullOrWhiteSpace(payload.CallerUserName) => "@"
                + payload.CallerUserName.TrimStart('@'),
            "Twitch" when !string.IsNullOrWhiteSpace(displayName) => "@" + displayName,
            "Discord" when ulong.TryParse(payload.CallerId, out var userId) && userId != 0 =>
                $"<@{userId}>",
            "Discord" when !string.IsNullOrWhiteSpace(displayName) => "@" + displayName,
            "Telegram" => BuildTelegramMention(payload, displayName),
            _ => null,
        };
    }

    private async Task SendTwitchAsync(
        CommandResponsePayload payload,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(payload.ReplyTo) || string.IsNullOrWhiteSpace(payload.Text))
        {
            return;
        }

        if (CanReply(payload))
        {
            try
            {
                var delivered = await grpcClient.Twitch.SendChatMessageAsync(
                    new TwitchChatSendRequest
                    {
                        Channel = payload.ReplyTo,
                        Message = payload.Text,
                        ReplyTo = payload.SourceMessageId ?? string.Empty,
                    },
                    cancellationToken
                );
                if (delivered)
                {
                    return;
                }
            }
            catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Ожидаемый best-effort fallback: reply недоступен, пробуем обычную отправку.
                logger?.LogDebug(
                    "Reply delivery failed; falling back to non-reply message ({Status})",
                    ex.StatusCode
                );
            }
        }

        var text = ApplyMention(payload.Text, BuildMention(payload), 0);
        await grpcClient.Twitch.SendChatMessageAsync(
            new TwitchChatSendRequest
            {
                Channel = payload.ReplyTo,
                Message = text,
                ReplyTo = string.Empty,
            },
            cancellationToken
        );
    }

    private async Task SendDiscordAsync(
        CommandResponsePayload payload,
        CancellationToken cancellationToken
    )
    {
        if (!ulong.TryParse(payload.ReplyTo, out var channelId))
        {
            return;
        }

        if (
            !string.IsNullOrWhiteSpace(payload.InteractionCorrelationId)
            && await TrySendDiscordInteractionAsync(payload, cancellationToken)
        )
        {
            return;
        }

        var canReply = CanReply(payload);
        var replyToMessageId = canReply ? long.Parse(payload.SourceMessageId ?? string.Empty) : 0L;

        if (payload.Attachments is { Count: > 0 })
        {
            foreach (var attachment in payload.Attachments)
            {
                await SendDiscordAttachmentAsync(
                    payload,
                    channelId,
                    attachment,
                    replyToMessageId,
                    cancellationToken
                );
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(payload.Text))
        {
            return;
        }

        if (canReply)
        {
            try
            {
                await grpcClient.Discord.SendMessageAsync(
                    channelId.ToString(),
                    payload.Text,
                    replyToMessageId,
                    cancellationToken
                );
                return;
            }
            catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Ожидаемый best-effort fallback: reply недоступен, пробуем обычную отправку.
                logger?.LogDebug(
                    "Reply delivery failed; falling back to non-reply message ({Status})",
                    ex.StatusCode
                );
            }
        }

        var text = ApplyMention(payload.Text, BuildMention(payload), DiscordMaxLength);
        await grpcClient.Discord.SendMessageAsync(channelId.ToString(), text, cancellationToken);
    }

    private async Task<bool> TrySendDiscordInteractionAsync(
        CommandResponsePayload payload,
        CancellationToken cancellationToken
    )
    {
        var request = new ProtoDiscord.DiscordInteractionResponseRequest
        {
            CorrelationId = payload.InteractionCorrelationId!,
            Text = payload.Text ?? string.Empty,
        };

        if (payload.Attachments is { Count: > 0 })
        {
            foreach (var attachment in payload.Attachments)
            {
                request.Attachments.Add(
                    new ProtoDiscord.DiscordInteractionAttachment
                    {
                        Url = attachment.Url,
                        FileName = attachment.FileName ?? string.Empty,
                        MimeType = attachment.MimeType ?? string.Empty,
                        Caption = attachment.Caption ?? string.Empty,
                        MediaKind = (int)attachment.Kind,
                    }
                );
            }
        }

        try
        {
            var result = await grpcClient.Discord.DeliverInteractionResponseAsync(
                request,
                cancellationToken
            );

            return result.Status == ProtoDiscord.DiscordInteractionDeliveryStatus.Delivered;
        }
        catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Interaction мог истечь или MARS.Discord недоступен — ответ уйдёт в канал.
            logger?.LogDebug(
                "Interaction delivery failed; falling back to channel message ({Status})",
                ex.StatusCode
            );
            return false;
        }
    }

    private async Task SendDiscordAttachmentAsync(
        CommandResponsePayload payload,
        ulong channelId,
        CommandAttachment attachment,
        long replyToMessageId,
        CancellationToken cancellationToken
    )
    {
        var caption = attachment.Caption ?? payload.Text;
        if (replyToMessageId > 0)
        {
            try
            {
                await grpcClient.Discord.SendFileAsync(
                    CreateDiscordFileRequest(channelId, attachment, caption, replyToMessageId),
                    cancellationToken
                );
                return;
            }
            catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Ожидаемый best-effort fallback: reply недоступен, пробуем обычную отправку.
                logger?.LogDebug(
                    "Reply delivery failed; falling back to non-reply message ({Status})",
                    ex.StatusCode
                );
            }
        }

        var fallbackCaption = ApplyMention(caption, BuildMention(payload), DiscordMaxLength);
        await grpcClient.Discord.SendFileAsync(
            CreateDiscordFileRequest(channelId, attachment, fallbackCaption, 0),
            cancellationToken
        );
    }

    private static ProtoDiscord.DiscordFileSendRequest CreateDiscordFileRequest(
        ulong channelId,
        CommandAttachment attachment,
        string? caption,
        long replyToMessageId
    )
    {
        return new ProtoDiscord.DiscordFileSendRequest
        {
            ChannelId = channelId.ToString(),
            FileUrl = attachment.Url,
            FileName = attachment.FileName ?? "file",
            MimeType = attachment.MimeType ?? string.Empty,
            Caption = caption ?? string.Empty,
            ReplyToMessageId = replyToMessageId,
            MediaKind = (int)attachment.Kind,
        };
    }

    private async Task SendTelegramAsync(
        CommandResponsePayload payload,
        CancellationToken cancellationToken
    )
    {
        if (!long.TryParse(payload.ReplyTo, out var chatId))
        {
            return;
        }

        var canReply = CanReply(payload);
        var replyToMessageId = canReply ? long.Parse(payload.SourceMessageId ?? string.Empty) : 0L;

        var attachment = payload.Attachments?.FirstOrDefault();
        if (attachment is not null)
        {
            var caption = attachment.Caption ?? payload.Text;
            if (canReply)
            {
                try
                {
                    var delivered = await grpcClient.Telegram.Messages.SendMediaAsync(
                        chatId,
                        attachment.Url,
                        attachment.FileName ?? string.Empty,
                        attachment.MimeType ?? string.Empty,
                        caption,
                        replyToMessageId,
                        (int)attachment.Kind,
                        attachment.DurationSeconds ?? 0,
                        attachment.Width ?? 0,
                        attachment.Height ?? 0,
                        cancellationToken
                    );
                    if (delivered)
                    {
                        return;
                    }
                }
                catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    // Ожидаемый best-effort fallback: reply недоступен, пробуем обычную отправку.
                    logger?.LogDebug(
                        "Reply delivery failed; falling back to non-reply message ({Status})",
                        ex.StatusCode
                    );
                }
            }

            var fallbackCaption = ApplyMention(caption, BuildMention(payload), TelegramMaxLength);
            var mediaDelivered = await grpcClient.Telegram.Messages.SendMediaAsync(
                chatId,
                attachment.Url,
                attachment.FileName ?? string.Empty,
                attachment.MimeType ?? string.Empty,
                fallbackCaption,
                0,
                (int)attachment.Kind,
                attachment.DurationSeconds ?? 0,
                attachment.Width ?? 0,
                attachment.Height ?? 0,
                cancellationToken
            );
            if (!mediaDelivered)
            {
                throw new InvalidOperationException("Не удалось отправить медиа в Telegram");
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(payload.Text))
        {
            return;
        }

        if (canReply)
        {
            try
            {
                var delivered = await grpcClient.Telegram.Messages.SendAsync(
                    chatId,
                    payload.Text,
                    replyToMessageId,
                    cancellationToken
                );
                if (delivered)
                {
                    return;
                }
            }
            catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Ожидаемый best-effort fallback: reply недоступен, пробуем обычную отправку.
                logger?.LogDebug(
                    "Reply delivery failed; falling back to non-reply message ({Status})",
                    ex.StatusCode
                );
            }
        }

        var text = ApplyMention(payload.Text, BuildMention(payload), TelegramMaxLength);
        var fallbackDelivered = await grpcClient.Telegram.Messages.SendAsync(
            chatId,
            text,
            cancellationToken
        );
        if (!fallbackDelivered)
        {
            throw new InvalidOperationException("Не удалось отправить сообщение в Telegram");
        }
    }

    private static string? BuildTelegramMention(CommandResponsePayload payload, string? displayName)
    {
        if (!long.TryParse(payload.CallerId, out var userId) || userId == 0)
        {
            return string.IsNullOrWhiteSpace(payload.CallerUserName)
                ? null
                : "@" + payload.CallerUserName.TrimStart('@');
        }

        var name = string.IsNullOrWhiteSpace(displayName) ? "пользователь" : displayName;
        return $"<a href=\"tg://user?id={userId}\">{WebUtility.HtmlEncode(name)}</a>";
    }

    private static string ApplyMention(string? text, string? mention, int maxLength)
    {
        var result = text ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(mention))
        {
            result = string.IsNullOrWhiteSpace(result) ? mention : $"{mention} {result}";
        }

        if (maxLength <= 0 || result.Length <= maxLength)
        {
            return result;
        }

        var truncateAt = Math.Max(0, maxLength - 10);
        return result[..truncateAt] + "\n\n[Ответ обрезан...]";
    }
}
