using static MARS.Shared.Constants.Settings.DiscordHealthCheckSettingConstants;

namespace MARS.Settings.Domain;

/// <summary>
/// Настройка технической проверки Discord: один канал на весь сервис.
/// </summary>
public sealed class DiscordHealthCheckSetting
{
    public int Id { get; set; } = SingletonId;

    public ulong? HealthCheckChannelId { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
