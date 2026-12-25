using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Observability;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using MARS.Shared.Contracts.Discord.Control;
using Microsoft.Extensions.Logging;

namespace MARS.Discord.Api.Grpc;

using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;

[ExcludeFromCodeCoverage]
public sealed class DiscordMessageGrpcService(
    IDiscordGatewayService gatewayService,
    IMediaArtifactDownloader mediaArtifactDownloader,
    IDiscordInteractionDelivery interactionDelivery,
    ILogger<DiscordMessageGrpcService> logger
) : DiscordMessageService.DiscordMessageServiceBase
{
    private const long MaxArtifactBytes = 19L * 1024 * 1024;

    /// <summary>
    /// Находится ли пользователь в голосовом канале указанной гильдии.
    /// </summary>
    /// <remarks>
    /// Голосовое состояние ищется по всем гильдиям бота, поэтому найденный
    /// канал дополнительно сверяется с гильдией запроса: иначе участник чужой
    /// гильдии подтвердил бы вход. Новых подключений и запросов в Discord нет —
    /// ответ строится на уже полученном кэше gateway.
    /// </remarks>
    public override Task<ProtoDiscord.DiscordUserVoiceResponse> IsUserInVoice(
        ProtoDiscord.DiscordUserVoiceRequest request,
        ServerCallContext context
    )
    {
        if (
            request is null
            || !ulong.TryParse(request.GuildId, out var guildId)
            || !ulong.TryParse(request.UserId, out var userId)
            || guildId == 0
            || userId == 0
        )
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Некорректные идентификаторы гильдии или пользователя"
                )
            );
        }

        if (!gatewayService.IsConnected)
        {
            throw new RpcException(
                new Status(StatusCode.Unavailable, "Discord клиент не подключён")
            );
        }

        var channelId = gatewayService.GetUserVoiceChannelId(userId);
        var inGuild = channelId is { } id && gatewayService.GetGuildIdWithChannel(id) == guildId;

        return Task.FromResult(
            new ProtoDiscord.DiscordUserVoiceResponse
            {
                InVoice = inGuild,
                ChannelId = inGuild
                    ? channelId!.Value.ToString(CultureInfo.InvariantCulture)
                    : string.Empty,
            }
        );
    }

    public override async Task<Google.Protobuf.WellKnownTypes.Empty> SendMessage(
        ProtoDiscord.DiscordMessageSendRequest request,
        ServerCallContext context
    )
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Message))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Пустое сообщение"));
        }

        if (!ulong.TryParse(request.ChannelId, out var channelId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Некорректный идентификатор канала")
            );
        }

        var result =
            request.ReplyToMessageId > 0
                ? await gatewayService.SendReplyAsync(
                    channelId,
                    request.Message,
                    (ulong)request.ReplyToMessageId,
                    context.CancellationToken
                )
                : await gatewayService.SendMessageAsync(
                    channelId,
                    request.Message,
                    context.CancellationToken
                );
        if (!result.Success)
        {
            logger.LogWarning("SendMessage failed for channel {ChannelId}", request.ChannelId);
            throw new RpcException(
                new Status(StatusCode.Internal, "Не удалось отправить сообщение")
            );
        }

        return new Google.Protobuf.WellKnownTypes.Empty();
    }

    public override async Task<Google.Protobuf.WellKnownTypes.Empty> SendFile(
        ProtoDiscord.DiscordFileSendRequest request,
        ServerCallContext context
    )
    {
        if (request is null || string.IsNullOrWhiteSpace(request.ChannelId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Некорректный запрос отправки файла")
            );
        }

        if (!ulong.TryParse(request.ChannelId, out var channelId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Некорректный идентификатор канала")
            );
        }

        if (string.IsNullOrWhiteSpace(request.FileUrl))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "URL артефакта обязателен")
            );
        }

        Stream stream;
        try
        {
            stream = await mediaArtifactDownloader.DownloadAsync(
                request.FileUrl,
                MaxArtifactBytes,
                context.CancellationToken
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                "Artifact download failed for channel {ChannelId}: {Error}",
                request.ChannelId,
                DiscordLogSanitizer.Describe(ex)
            );
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Артефакт больше 19 МБ или недоступен")
            );
        }

        await using (stream)
        {
            var result = await gatewayService.SendFileAsync(
                channelId,
                stream,
                string.IsNullOrWhiteSpace(request.FileName) ? "file" : request.FileName,
                string.IsNullOrWhiteSpace(request.Caption) ? null : request.Caption,
                (ulong)Math.Max(0, request.ReplyToMessageId),
                request.MediaKind,
                context.CancellationToken
            );

            if (!result.Success)
            {
                logger.LogWarning("SendFile failed for channel {ChannelId}", request.ChannelId);
                throw new RpcException(
                    new Status(StatusCode.Internal, "Не удалось отправить файл")
                );
            }
        }

        return new Google.Protobuf.WellKnownTypes.Empty();
    }

    public override async Task<ProtoDiscord.DiscordInteractionResponseResult> DeliverInteractionResponse(
        ProtoDiscord.DiscordInteractionResponseRequest request,
        ServerCallContext context
    )
    {
        if (request is null || string.IsNullOrWhiteSpace(request.CorrelationId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Корреляция interaction обязательна")
            );
        }

        if (string.IsNullOrWhiteSpace(request.Text) && request.Attachments.Count == 0)
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Пустой ответ для interaction")
            );
        }

        var attachments = request
            .Attachments.Select(attachment => new DiscordInteractionDeliveryAttachment(
                attachment.Url,
                attachment.FileName,
                attachment.MimeType,
                attachment.Caption,
                attachment.MediaKind
            ))
            .ToArray();
        var status = await interactionDelivery.DeliverAsync(
            request.CorrelationId,
            request.Text,
            attachments,
            context.CancellationToken
        );

        return new ProtoDiscord.DiscordInteractionResponseResult
        {
            Status = status switch
            {
                Application.Models.DiscordInteractionDeliveryStatus.Delivered => ProtoDiscord
                    .DiscordInteractionDeliveryStatus
                    .Delivered,
                Application.Models.DiscordInteractionDeliveryStatus.NotFound => ProtoDiscord
                    .DiscordInteractionDeliveryStatus
                    .NotFound,
                _ => ProtoDiscord.DiscordInteractionDeliveryStatus.Failed,
            },
        };
    }
}
