using MARS.Telegram.Models;

namespace MARS.Telegram.Models;

/// <summary>Результат доставки алерта в Telegram.</summary>
public class TelegramAlertResult
{
    /// <summary>Сколько чатов получили сообщение.</summary>
    public int Recipients { get; set; }
}
