namespace MARS.Telegram.Domain.Entities;

/// <summary>
/// Техническое состояние MTProto-бота. Одна строка на сервис (<see cref="Id"/> = 1).
/// </summary>
public class TelegramBotState
{
    public int Id { get; set; } = 1;

    /// <summary>Состояние потока обновлений (pts/qts/seq) в JSON.</summary>
    public string BotUpdatesState { get; set; } = string.Empty;
}
