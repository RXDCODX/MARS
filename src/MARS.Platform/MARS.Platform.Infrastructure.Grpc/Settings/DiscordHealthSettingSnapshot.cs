namespace MARS.Platform.Infrastructure.Grpc.Settings;

/// <summary>Настройка техканала проверки Discord в виде, удобном потребителю.</summary>
public sealed record DiscordHealthSettingSnapshot(
    bool Configured,
    ulong? ChannelId,
    DateTimeOffset? UpdatedAtUtc
);
