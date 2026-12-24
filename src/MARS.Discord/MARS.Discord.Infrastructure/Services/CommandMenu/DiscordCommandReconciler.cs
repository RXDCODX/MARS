using MARS.Discord.Application.Models;

namespace MARS.Discord.Infrastructure.Services.CommandMenu;

/// <summary>
/// Сравнивает желаемое меню с уже зарегистрированным в гильдии: недостающие
/// команды создаёт, изменившиеся обновляет, а устаревшие удаляет.
/// </summary>
public static class DiscordCommandReconciler
{
    public static DiscordCommandPlan BuildPlan(
        IEnumerable<DiscordCommandSnapshot>? existing,
        IEnumerable<DiscordCommandDefinition>? desired
    )
    {
        var existingByName = new Dictionary<string, DiscordCommandSnapshot>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var snapshot in existing ?? [])
        {
            existingByName.TryAdd(snapshot.Name, snapshot);
        }

        var create = new List<DiscordCommandDefinition>();
        var update = new List<DiscordCommandUpdate>();

        foreach (var command in desired ?? [])
        {
            if (existingByName.Remove(command.Name, out var snapshot))
            {
                if (!IsSame(snapshot, command))
                {
                    update.Add(new DiscordCommandUpdate(snapshot, command));
                }
            }
            else
            {
                create.Add(command);
            }
        }

        var delete = existingByName
            .Values.OrderBy(snapshot => snapshot.Name, StringComparer.Ordinal)
            .ToArray();

        return new DiscordCommandPlan(create, update, delete);
    }

    private static bool IsSame(DiscordCommandSnapshot snapshot, DiscordCommandDefinition definition)
    {
        return string.Equals(snapshot.Name, definition.Name, StringComparison.Ordinal)
            && string.Equals(snapshot.Description, definition.Description, StringComparison.Ordinal)
            && snapshot.IsAdmin == definition.IsAdmin
            && OptionsEqual(snapshot.Options, definition.Options);
    }

    private static bool OptionsEqual(
        IReadOnlyList<DiscordCommandOptionDefinition> existing,
        IReadOnlyList<DiscordCommandOptionDefinition> desired
    )
    {
        if (existing.Count != desired.Count)
        {
            return false;
        }

        for (var index = 0; index < existing.Count; index++)
        {
            var left = existing[index];
            var right = desired[index];

            if (
                !string.Equals(left.Name, right.Name, StringComparison.Ordinal)
                || !string.Equals(left.Description, right.Description, StringComparison.Ordinal)
                || left.Required != right.Required
                || left.Kind != right.Kind
            )
            {
                return false;
            }
        }

        return true;
    }
}
