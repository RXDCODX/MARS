namespace MARS.Discord.Application.Models;

/// <summary>Состояние подключения gateway Discord.</summary>
public enum DiscordGatewayConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Reconnecting,
    Faulted,
}
