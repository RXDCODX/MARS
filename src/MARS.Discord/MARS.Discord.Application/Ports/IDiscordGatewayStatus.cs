using MARS.Discord.Application.Models;

namespace MARS.Discord.Application.Ports;

/// <summary>
/// Минимальная поверхность шлюза Discord, нужная API-слою.
/// </summary>
public interface IDiscordGatewayStatus
{
    bool IsConnected { get; }

    Task<DiscordOperationResult> SendMessageAsync(
        ulong channelId,
        string message,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Текстовые каналы всех гильдий бота. Пустой список, если клиент ещё
    /// не подключён.
    /// </summary>
    Task<IReadOnlyList<DiscordChannelOption>> ListGuildTextChannelsAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Текущее диагностическое состояние gateway. Снимок согласован и не
    /// бросает исключений даже до первого подключения.
    /// </summary>
    DiscordGatewayStatusSnapshot GetGatewayStatus();

    /// <summary>Ручной перезапуск gateway с пересозданием клиента.</summary>
    Task<DiscordReconnectResult> ReconnectWithRebuildAsync(
        CancellationToken cancellationToken = default
    );
}
