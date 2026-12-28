namespace MARS.Settings.Application;

/// <summary>Текущая настройка техканала проверки Discord.</summary>
public sealed record DiscordHealthCheckSettingSnapshot(ulong? ChannelId, DateTime? UpdatedAtUtc);
