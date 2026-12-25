namespace MARS.Discord.Application.Models;

/// <summary>Опция нативной slash-команды Discord.</summary>
public sealed record DiscordCommandOptionDefinition(
    string Name,
    string Description,
    bool Required,
    DiscordCommandOptionKind Kind = DiscordCommandOptionKind.String
);
