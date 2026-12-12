using System.Text.Json.Serialization;

namespace MARS.Telegram.Host.Services.BotApi;

/// <summary>
/// Команда в том виде, в каком её принимает Bot API: имя без косой черты и
/// описание, которые пользователь видит в меню бота.
/// </summary>
public sealed record TelegramBotCommand(
    [property: JsonPropertyName("command")] string Command,
    [property: JsonPropertyName("description")] string Description
);
