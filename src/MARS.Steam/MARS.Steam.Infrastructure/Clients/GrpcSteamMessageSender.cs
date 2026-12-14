using System.Globalization;
using Grpc.Net.ClientFactory;
using MARS.Steam.Application.Ports;
using Microsoft.Extensions.Logging;
using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;
using ProtoTwitch = MARS.Shared.Contracts.Twitch.Control;

namespace MARS.Steam.Infrastructure.Clients;

/// <summary>
/// Discord и Twitch через уже зарегистрированные именованные gRPC-клиенты.
/// </summary>
/// <remarks>
/// Клиенты берутся из <see cref="GrpcClientFactory"/>, а не через
/// <c>IMarsGrpcClient</c>: метода проверки голоса в фасаде нет, а плодить его
/// копию в общем проекте платформы ради одного сервиса не нужно — адреса и
/// ключ уже настроены общими <c>AddMarsGrpcClient</c>.
/// </remarks>
public sealed class GrpcSteamMessageSender(
    GrpcClientFactory clientFactory,
    ILogger<GrpcSteamMessageSender> logger
) : ISteamMessageSender
{
    public async Task<bool?> IsUserInVoiceAsync(
        string guildId,
        string discordUserId,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var response = await clientFactory
                .CreateClient<ProtoDiscord.DiscordMessageService.DiscordMessageServiceClient>(
                    "Discord"
                )
                .IsUserInVoiceAsync(
                    new ProtoDiscord.DiscordUserVoiceRequest
                    {
                        GuildId = guildId,
                        UserId = discordUserId,
                    },
                    cancellationToken: cancellationToken
                );

            return response.InVoice;
        }
        catch (Exception ex)
        {
            // null, а не false: «не знаем» не должно превращаться в «не в голосе»,
            // иначе ссылка молча уйдёт в Twitch вместо Discord.
            logger.LogError(
                ex,
                "Не удалось проверить голосовой канал Discord для {UserId}",
                discordUserId
            );

            return null;
        }
    }

    public async Task SendDiscordAsync(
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

    public async Task SendTwitchAsync(
        string twitchLogin,
        string message,
        CancellationToken cancellationToken = default
    )
    {
        var result = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .SendChatMessageAsync(
                new ProtoTwitch.TwitchChatSendRequest
                {
                    Channel = twitchLogin,
                    Message = message,
                    ReplyTo = string.Empty,
                },
                cancellationToken: cancellationToken
            );

        if (!result.Success)
        {
            // gRPC-статус OK при success=false: это отказ бизнес-уровня, и
            // молчать о нём нельзя — иначе ссылка «отправлена», а её нет.
            throw new InvalidOperationException(
                $"Twitch не принял сообщение в канал {twitchLogin}."
            );
        }
    }
}
