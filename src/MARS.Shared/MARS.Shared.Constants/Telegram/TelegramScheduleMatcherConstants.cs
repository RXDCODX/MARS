namespace MARS.Shared.Constants.Telegram;

/// <summary>Допуск сверки расписания автопостинга Telegram.</summary>
public static class TelegramScheduleMatcherConstants
{
    /// <summary>
    /// Допуск сравнения времени. WTelegram округляет время отправки, и точное
    /// сравнение создавало бы дубликаты уже отложенных сообщений на каждом проходе.
    /// </summary>
    public static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(2);
}
