namespace MARS.Platform.Infrastructure.Grpc.Settings;

/// <summary>Настройка техканала проверки Discord из MARS.Settings.</summary>
public interface ISettingsHealthApi
{
    Task<DiscordHealthSettingSnapshot> GetDiscordHealthChannelAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary><c>null</c> очищает техканал.</summary>
    Task<DiscordHealthSettingSnapshot> SetDiscordHealthChannelAsync(
        ulong? channelId,
        CancellationToken cancellationToken = default
    );
}
