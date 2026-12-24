namespace MARS.Discord.Application.Models;

/// <summary>План полной сверки меню одной гильдии.</summary>
public sealed record DiscordCommandPlan(
    IReadOnlyList<DiscordCommandDefinition> Create,
    IReadOnlyList<DiscordCommandUpdate> Update,
    IReadOnlyList<DiscordCommandSnapshot> Delete
);
