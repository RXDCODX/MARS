namespace MARS.Steam.Domain.Entities;

/// <summary>
/// Стример, за целями которого следит сервис, и каналы, куда уходит ссылка.
/// </summary>
/// <remarks>
/// Discord-канал необязателен: без него ссылка уходит в Twitch-чат. Привязка к
/// гильдии нужна только для проверки, сидит ли цель в голосовом канале.
/// </remarks>
public class SteamStreamer
{
    public long Id { get; set; }

    public string TwitchLogin { get; set; } = string.Empty;

    public string? TwitchId { get; set; }

    public string? DiscordGuildId { get; set; }

    public string? DiscordChannelId { get; set; }

    public bool IsEnabled { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<SteamTarget> Targets { get; set; } = [];
}
