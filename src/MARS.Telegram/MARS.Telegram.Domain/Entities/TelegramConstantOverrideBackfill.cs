namespace MARS.Telegram.Domain.Entities;

/// <summary>
/// Строка переноса локального переопределения константы в MARS.Admin: значение
/// из прежней таблицы TelegramRootState ждёт отправки в Admin и удаляется после
/// успешной записи.
/// </summary>
public class TelegramConstantOverrideBackfill
{
    public string Key { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;
}
