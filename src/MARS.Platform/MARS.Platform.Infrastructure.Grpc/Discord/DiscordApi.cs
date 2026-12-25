using System.Diagnostics.CodeAnalysis;
using Google.Protobuf.WellKnownTypes;
using Grpc.Net.ClientFactory;
using MARS.Discord.Models;
using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;

namespace MARS.Platform.Infrastructure.Grpc.Discord;

[ExcludeFromCodeCoverage]
internal sealed class DiscordApi(GrpcClientFactory clientFactory) : IDiscordApi
{
    public async Task SendMessageAsync(
        string channelId,
        string message,
        CancellationToken cancellationToken = default
    )
    {
        await SendMessageAsync(channelId, message, 0, cancellationToken);
    }

    public async Task SendMessageAsync(
        string channelId,
        string message,
        long replyToMessageId,
        CancellationToken cancellationToken = default
    )
    {
        await clientFactory
            .CreateClient<ProtoDiscord.DiscordMessageService.DiscordMessageServiceClient>("Discord")
            .SendMessageAsync(
                new ProtoDiscord.DiscordMessageSendRequest
                {
                    ChannelId = channelId,
                    Message = message,
                    ReplyToMessageId = replyToMessageId,
                },
                cancellationToken: cancellationToken
            );
    }

    public async Task SendFileAsync(
        ProtoDiscord.DiscordFileSendRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await clientFactory
            .CreateClient<ProtoDiscord.DiscordMessageService.DiscordMessageServiceClient>("Discord")
            .SendFileAsync(request, cancellationToken: cancellationToken);
    }

    public async Task<DiscordInteractionDeliveryStatus> DeliverInteractionResponseAsync(
        DiscordInteractionDeliveryRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var protoRequest = new ProtoDiscord.DiscordInteractionResponseRequest
        {
            CorrelationId = request.CorrelationId,
            Text = request.Text,
        };

        if (request.Attachments is { Count: > 0 })
        {
            foreach (var attachment in request.Attachments)
            {
                protoRequest.Attachments.Add(
                    new ProtoDiscord.DiscordInteractionAttachment
                    {
                        Url = attachment.Url,
                        FileName = attachment.FileName,
                        MimeType = attachment.MimeType,
                        Caption = attachment.Caption,
                        MediaKind = attachment.MediaKind,
                    }
                );
            }
        }

        var result = await clientFactory
            .CreateClient<ProtoDiscord.DiscordMessageService.DiscordMessageServiceClient>("Discord")
            .DeliverInteractionResponseAsync(protoRequest, cancellationToken: cancellationToken)
            .ResponseAsync;

        return result.Status switch
        {
            ProtoDiscord.DiscordInteractionDeliveryStatus.Delivered =>
                DiscordInteractionDeliveryStatus.Delivered,
            ProtoDiscord.DiscordInteractionDeliveryStatus.NotFound =>
                DiscordInteractionDeliveryStatus.NotFound,
            ProtoDiscord.DiscordInteractionDeliveryStatus.Failed =>
                DiscordInteractionDeliveryStatus.Failed,
            _ => DiscordInteractionDeliveryStatus.Unspecified,
        };
    }
}
