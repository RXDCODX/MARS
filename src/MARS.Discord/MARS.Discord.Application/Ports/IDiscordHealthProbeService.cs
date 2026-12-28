using MARS.Discord.Application.Models;

namespace MARS.Discord.Application.Ports;

/// <summary>
/// Периодическая проверка техканала: сообщение через REST должно вернуться
/// событием gateway за отведённое время.
/// </summary>
public interface IDiscordHealthProbeService
{
    DiscordHealthProbeStatusSnapshot GetStatus();

    Task<DiscordHealthProbeResult> RunManualAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Сохраняет техканал в MARS.Settings и только после успешной записи
    /// обновляет состояние в памяти. <c>null</c> очищает канал.
    /// </summary>
    Task<DiscordOperationResult> SetChannelAsync(
        ulong? channelId,
        CancellationToken cancellationToken = default
    );
}
