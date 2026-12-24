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

    public async Task<ProtoDiscord.DiscordInteractionResponseResult> DeliverInteractionResponseAsync(
        ProtoDiscord.DiscordInteractionResponseRequest request,
        CancellationToken cancellationToken = default
    )
    {
        return await clientFactory
            .CreateClient<ProtoDiscord.DiscordMessageService.DiscordMessageServiceClient>("Discord")
            .DeliverInteractionResponseAsync(request, cancellationToken: cancellationToken)
            .ResponseAsync;
    }
}
