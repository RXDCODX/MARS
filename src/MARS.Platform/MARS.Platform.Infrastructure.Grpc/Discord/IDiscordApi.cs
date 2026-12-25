using System.Diagnostics.CodeAnalysis;
using Google.Protobuf.WellKnownTypes;
using MARS.Discord.Models;
using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;

namespace MARS.Platform.Infrastructure.Grpc.Discord;

public interface IDiscordApi
{
    Task SendMessageAsync(
        string channelId,
        string message,
        CancellationToken cancellationToken = default
    );

    Task SendMessageAsync(
        string channelId,
        string message,
        long replyToMessageId,
        CancellationToken cancellationToken = default
    );

    Task SendFileAsync(
        ProtoDiscord.DiscordFileSendRequest request,
        CancellationToken cancellationToken = default
    );

    Task<DiscordInteractionDeliveryStatus> DeliverInteractionResponseAsync(
        DiscordInteractionDeliveryRequest request,
        CancellationToken cancellationToken = default
    );
}
