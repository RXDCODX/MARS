namespace MARS.Discord.Application.Configuration;

public class DiscordConfiguration
{
    public static readonly string Configuration = "DiscordConfig";

    public string Token { get; set; } = string.Empty;

    public ulong[] AdminIdsArray { get; set; } = [];

    /// <summary>
    /// Пользователь, присутствие которого в голосовом канале включает релей TTS.
    /// Ноль — релей выключен.
    /// </summary>
    public ulong TtsRelayTargetUserId { get; set; }

    /// <summary>
    /// Голосовой канал, в который бот заходит для релея TTS. Ноль — релей выключен.
    /// </summary>
    public ulong TtsRelayTargetVoiceChannelId { get; set; }
}
