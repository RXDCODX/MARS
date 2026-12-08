namespace MARS.Telegram.Application.Models;

/// <summary>
/// Состояние пользовательского подключения к Telegram.
/// </summary>
public enum TelegramConnectionState
{
    /// <summary>Клиента нет, выполняется попытка входа.</summary>
    Connecting,

    /// <summary>Клиент вошёл и слушает обновления.</summary>
    Connected,

    /// <summary>
    /// Вход упёрся в подтверждение: нужен код, пароль или новая сессия. Повторы
    /// бессмысленны до <c>ReLoginAsync</c> или приёма кода.
    /// </summary>
    AwaitingAuth,

    /// <summary>Подключение потеряно или вход не удался по сетевой причине.</summary>
    Disconnected,
}
