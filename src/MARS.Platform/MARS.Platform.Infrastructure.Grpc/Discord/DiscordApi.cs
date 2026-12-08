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
        await clientFactory
            .CreateClient<ProtoDiscord.DiscordMessageService.DiscordMessageServiceClient>("Discord")
            .SendMessageAsync(
                new ProtoDiscord.DiscordMessageSendRequest
                {
                    ChannelId = channelId,
                    Message = message,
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

    public async Task PlaySpeechAsync(
        byte[] wav,
        string text,
        CancellationToken cancellationToken = default
    )
    {
        await clientFactory
            .CreateClient<ProtoDiscord.DiscordMessageService.DiscordMessageServiceClient>("Discord")
            .PlaySpeechAsync(
                new ProtoDiscord.DiscordPlaySpeechRequest
                {
                    Wav = Google.Protobuf.ByteString.CopyFrom(wav),
                    Text = text ?? string.Empty,
                },
                cancellationToken: cancellationToken
            );
    }

    public async Task<bool> GetSpeechRoutingEnabledAsync(
        CancellationToken cancellationToken = default
    )
    {
        var state = await clientFactory
            .CreateClient<ProtoDiscord.DiscordMessageService.DiscordMessageServiceClient>("Discord")
            .GetSpeechRoutingStateAsync(
                new Google.Protobuf.WellKnownTypes.Empty(),
                cancellationToken: cancellationToken
            );

        return state.Enabled;
    }
}
