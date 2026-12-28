using MARS.Discord.Application.Models;

namespace MARS.Discord.Application.Ports;

/// <summary>Независимый от gateway REST-клиент Discord для технической пробы.</summary>
public interface IDiscordProbeRestClient
{
    Task<DiscordProbeSendResult> SendMessageAsync(
        ulong channelId,
        string content,
        CancellationToken cancellationToken = default
    );

    Task<DiscordProbeDeleteResult> DeleteMessageAsync(
        ulong channelId,
        ulong messageId,
        CancellationToken cancellationToken = default
    );
}
