using MARS.Settings.Domain;

namespace MARS.Settings.Application;

/// <summary>Порт хранения настройки техканала проверки Discord.</summary>
public interface IDiscordHealthCheckSettingRepository
{
    /// <summary>Строка настройки или <c>null</c>, если её ещё нет.</summary>
    Task<DiscordHealthCheckSetting?> GetAsync(CancellationToken cancellationToken);

    Task SetChannelIdAsync(
        ulong? channelId,
        DateTime updatedAtUtc,
        CancellationToken cancellationToken
    );
}
