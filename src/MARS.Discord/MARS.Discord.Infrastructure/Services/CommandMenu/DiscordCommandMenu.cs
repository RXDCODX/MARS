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

            var description = NormalizeDescription(command.Description, name);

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
    /// Пустое описание Discord не принимает; имя команды уже говорит о ней
    /// больше, чем пустая строка, поэтому оно и становится описанием.
    /// </summary>
    private static string NormalizeDescription(string? description, string name)
    {
        var text = (description ?? string.Empty).Trim();

        if (text.Length == 0)
        {
            text = name;
        }

        return text.Length <= MaxDescriptionLength ? text : Truncate(text);
    }

    /// <summary>
    /// Обрезает описание по пределу Discord, не разрывая суррогатную пару:
    /// половинка эмодзи делает команду невалидной.
    /// </summary>
    private static string Truncate(string description)
    {
        var length = char.IsHighSurrogate(description[MaxDescriptionLength - 1])
            ? MaxDescriptionLength - 1
            : MaxDescriptionLength;

        return description[..length];
    }
}
