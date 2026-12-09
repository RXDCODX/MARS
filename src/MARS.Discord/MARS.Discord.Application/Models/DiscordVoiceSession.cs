namespace MARS.Discord.Application.Models;

/// <summary>
/// Voice-сессия Discord, которую бот получает от gateway и передаёт внешнему
/// узлу Lavalink для отправки медиа.
/// </summary>
/// <param name="GuildId">Гильдия, в которой находится голосовой канал.</param>
/// <param name="ChannelId">
/// Голосовой канал, в который вошёл бот. Lavalink 4.2+ с обязательным DAVE
/// (E2EE) не может открыть соединение без channelId.
/// </param>
/// <param name="SessionId">Voice session id из <c>VOICE_STATE_UPDATE</c>.</param>
/// <param name="Token">Voice token из <c>VOICE_SERVER_UPDATE</c>. Секрет: не логировать.</param>
/// <param name="Endpoint">
/// Voice endpoint из <c>VOICE_SERVER_UPDATE</c>. Секрет: не логировать.
/// </param>
public sealed record DiscordVoiceSession(
    ulong GuildId,
    ulong ChannelId,
    string SessionId,
    string Token,
    string Endpoint
)
{
    /// <summary>
    /// Представление без token и endpoint, чтобы случайный лог не раскрыл секреты.
    /// </summary>
    public override string ToString() =>
        $"DiscordVoiceSession {{ GuildId = {GuildId}, ChannelId = {ChannelId}, SessionId = {SessionId} }}";
}
