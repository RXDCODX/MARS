namespace MARS.Telegram.Host.Services.BotApi;

/// <summary>
/// Готовый к публикации список команд и записи каталога, которые в него не
/// попали, — их причина нужна журналу, иначе пропавшая команда выглядит как
/// ошибка каталога, а не как отказ Telegram.
/// </summary>
public sealed record TelegramCommandMenuResult(
    IReadOnlyList<TelegramBotCommand> Commands,
    IReadOnlyList<string> Rejected
);
