using MARS.Discord.Application.Models;
using static MARS.Shared.Constants.Discord.DiscordCommandMenuConstants;
using Contracts = MARS.Shared.Contracts.Commands.Catalog;

namespace MARS.Discord.Infrastructure.Services.CommandMenu;

/// <summary>
/// Приводит каталог MARS.Commands к ограничениям нативных slash-команд Discord:
/// имя 1–32 символа из <c>[a-z0-9_-]</c>, описание 1–100 символов, не больше
/// 100 команд. Встроенная <c>/play</c> всегда добавляется публикатором и
/// сохраняет обязательную опцию <c>query</c>.
/// </summary>
public static class DiscordCommandMenu
{
    public static DiscordCommandMenuResult Build(IEnumerable<Contracts.DiscordCommand>? catalog)
    {
        var commands = new List<DiscordCommandDefinition>();
        var rejected = new List<string>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        commands.Add(
            new DiscordCommandDefinition(
                PlayCommandName,
                PlayDescription,
                false,
                [
                    new DiscordCommandOptionDefinition(
                        PlayQueryOptionName,
                        PlayQueryDescription,
                        true
                    ),
                ]
            )
        );
        names.Add(PlayCommandName);

        foreach (var command in catalog ?? [])
        {
            var name = NormalizeName(command.Name);

            // /play обслуживает сам MARS.Discord: его определение всегда встроенное.
            if (name == PlayCommandName)
            {
                continue;
            }

            if (!IsValidName(name))
            {
                rejected.Add(
                    $"/{name}: имя не из [a-z0-9_-] или длиной не 1–{MaxCommandLength} символов"
                );
                continue;
            }

            var description = NormalizeDescription(command.Description);

            if (!IsValidDescription(description))
            {
                rejected.Add(
                    $"/{name}: описание должно быть длиной 1–{MaxDescriptionLength} символов"
                );
                continue;
            }

            if (!names.Add(name))
            {
                rejected.Add($"/{name}: повтор имени");
                continue;
            }

            if (commands.Count == MaxCommands)
            {
                rejected.Add($"/{name}: сверх лимита {MaxCommands} команд");
                continue;
            }

            commands.Add(
                new DiscordCommandDefinition(
                    name,
                    description,
                    command.IsAdmin,
                    [
                        new DiscordCommandOptionDefinition(
                            InputOptionName,
                            InputOptionDescription,
                            false
                        ),
                    ]
                )
            );
        }

        return new DiscordCommandMenuResult(commands, rejected);
    }

    private static string NormalizeName(string? name) =>
        (name ?? string.Empty).Trim().TrimStart('/').ToLowerInvariant();

    private static bool IsValidName(string name)
    {
        if (name.Length == 0 || name.Length > MaxCommandLength)
        {
            return false;
        }

        foreach (var symbol in name)
        {
            if (symbol is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-')
            {
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>
    /// Описание не заменяется именем и не обрезается: иначе пользователь видел
    /// бы в Discord не то, что задумано каталогом, а молчаливо испорченный текст.
    /// </summary>
    private static string NormalizeDescription(string? description) =>
        (description ?? string.Empty).Trim();

    private static bool IsValidDescription(string description) =>
        description.Length is > 0 and <= MaxDescriptionLength;
}
