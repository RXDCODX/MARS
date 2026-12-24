namespace MARS.Discord.Application.Models;

/// <summary>Уже зарегистрированная в Discord команда в терминах сверки меню.</summary>
public sealed record DiscordCommandSnapshot(
    ulong Id,
    string Name,
    string Description,
    bool IsAdmin,
    IReadOnlyList<DiscordCommandOptionDefinition> Options
);
