namespace MARS.Steam.Application.Ports;

/// <summary>
/// Исходящие сообщения в Discord и Twitch через существующие gRPC-клиенты.
/// </summary>
public interface ISteamMessageSender
{
    /// <summary>
    /// Сидит ли Discord-пользователь в голосовом канале гильдии.
    /// <c>null</c> — проверка недоступна: отправлять в этом случае нельзя,
    /// иначе ссылка уйдёт не туда, куда её ждали.
    /// </summary>
    Task<bool?> IsUserInVoiceAsync(
        string guildId,
        string discordUserId,
        CancellationToken cancellationToken = default
    );

    Task SendDiscordAsync(
        string channelId,
        string message,
        CancellationToken cancellationToken = default
    );

    Task SendTwitchAsync(
        string twitchLogin,
        string message,
        CancellationToken cancellationToken = default
    );
}
