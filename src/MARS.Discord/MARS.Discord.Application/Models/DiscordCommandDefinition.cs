namespace MARS.Discord.Application.Models;

/// <summary>Нормализованное описание slash-команды для публикации в Discord.</summary>
public sealed record DiscordCommandDefinition(
    string Name,
    string Description,
    bool IsAdmin,
    IReadOnlyList<DiscordCommandOptionDefinition> Options
);
