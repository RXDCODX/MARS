namespace MARS.Discord.Application.Models;

/// <summary>Изменение существующей команды гильдии по плану сверки.</summary>
public sealed record DiscordCommandUpdate(
    DiscordCommandSnapshot Existing,
    DiscordCommandDefinition Desired
);
