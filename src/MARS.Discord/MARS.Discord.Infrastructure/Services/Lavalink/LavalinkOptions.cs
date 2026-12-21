using static MARS.Shared.Constants.Discord.LavalinkOptionsConstants;

namespace MARS.Discord.Infrastructure.Services.Lavalink;

/// <summary>
/// Настройки узла Lavalink v4. Отдельная секция, а не ServiceEndpoints:
/// узел — не HTTP-сервис MARS, у него свой пароль и WebSocket.
/// </summary>
public sealed class LavalinkOptions
{
    /// <summary>
    /// Хост узла. В compose это DNS-имя сервиса (<c>lavalink</c>), локально — localhost.
    /// </summary>
    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 2333;

    /// <summary>
    /// Пароль узла. Передаётся как значение заголовка Authorization без схемы.
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Имя клиента в заголовке Client-Name. Lavalink ожидает формат NAME/VERSION.
    /// </summary>
    public string ClientName { get; set; } = "MARS.Discord/1.0";

    /// <summary>
    /// Id бота для заголовка User-Id. Используется, если ConnectAsync вызван
    /// без явного id.
    /// </summary>
    public string UserId { get; set; } = string.Empty;
}
