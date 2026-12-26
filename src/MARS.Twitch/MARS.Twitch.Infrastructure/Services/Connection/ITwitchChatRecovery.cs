namespace MARS.Twitch.Infrastructure.Services.Connection;

/// <summary>
/// Принудительное пересоздание подключения чата Twitch с полным разрывом
/// старого транспорта. Используется монитором живости, когда клиент выглядит
/// подключённым, но перестал получать и отправлять данные.
/// </summary>
public interface ITwitchChatRecovery
{
    Task<bool> ForceReconnectAsync(string reason, CancellationToken cancellationToken = default);
}
