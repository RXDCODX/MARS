namespace MARS.Discord.Application.Models;

/// <summary>
/// Готовое меню slash-команд и записи каталога, которые не прошли ограничения
/// Discord. Причины отказа нужны журналу, чтобы пропажа команды не выглядела
/// ошибкой каталога.
/// </summary>
public sealed record DiscordCommandMenuResult(
    IReadOnlyList<DiscordCommandDefinition> Commands,
    IReadOnlyList<string> Rejected
);
