namespace MARS.Telegram.Host.Services.BotApi;

/// <summary>
/// Итог вызова Bot API: Telegram отвечает либо <c>ok: true</c>, либо описанием
/// ошибки, и описание — единственное, что объясняет отказ.
/// </summary>
public sealed record TelegramBotApiResult(bool Ok, string? Error)
{
    public static TelegramBotApiResult Success() => new(true, null);

    public static TelegramBotApiResult Failure(string error) => new(false, error);
}
