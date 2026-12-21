using MARS.Shared.Contracts.Commands.Catalog;

namespace MARS.Telegram.Host.Services.BotApi;

/// <summary>
/// Приводит каталог MARS.Commands к ограничениям Bot API: имя — 1–32 символа из
/// <c>[a-z0-9_]</c>, описание — 3–256 символов, не больше 100 команд в меню.
/// </summary>
/// <remarks>
/// Одна неподходящая запись не должна отменять всю публикацию: Telegram отвечает
/// 400 на список целиком, поэтому такие записи отбрасываются и перечисляются в
/// журнале, а остальные команды попадают в меню.
/// </remarks>
public static class TelegramCommandMenu
{
    private const int MaxCommands = 100;
    private const int MaxCommandLength = 32;
    private const int MaxDescriptionLength = 256;
    private const int MinDescriptionLength = 3;

    public static TelegramCommandMenuResult Build(IEnumerable<TelegramCommand> catalog)
    {
        var commands = new List<TelegramBotCommand>();
        var rejected = new List<string>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var command in catalog)
        {
            var name = NormalizeName(command.Name);

            if (command.IsAdmin)
            {
                rejected.Add($"/{name}: администраторская команда");
                continue;
            }

            if (!IsValidName(name))
            {
                rejected.Add(
                    $"/{name}: имя не из [a-z0-9_] или длиннее {MaxCommandLength} символов"
                );
                continue;
            }

            var description = NormalizeDescription(command.Description, name);

            if (description is null)
            {
                rejected.Add($"/{name}: описание короче {MinDescriptionLength} символов");
                continue;
            }

            // Имя занимается только принятой командой: иначе запись с пустым
            // описанием «съедала» бы имя у следующей, валидной.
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

            commands.Add(new TelegramBotCommand(name, description));
        }

        return new TelegramCommandMenuResult(commands, rejected);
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
            if (symbol is >= 'a' and <= 'z' or >= '0' and <= '9' or '_')
            {
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>
    /// Описание короче трёх символов Telegram не принимает. Имя команды уже
    /// говорит о ней больше, чем пустая строка, поэтому оно и становится
    /// описанием — если само достаточно длинное.
    /// </summary>
    private static string? NormalizeDescription(string? description, string name)
    {
        var text = (description ?? string.Empty).Trim();

        if (text.Length < MinDescriptionLength)
        {
            text = name;
        }

        if (text.Length < MinDescriptionLength)
        {
            return null;
        }

        return Truncate(text);
    }

    /// <summary>
    /// Обрезает описание по пределу Bot API, не разрывая суррогатную пару: иначе
    /// половинка эмодзи превращает весь запрос в 400.
    /// </summary>
    private static string Truncate(string description)
    {
        if (description.Length <= MaxDescriptionLength)
        {
            return description;
        }

        var length = char.IsHighSurrogate(description[MaxDescriptionLength - 1])
            ? MaxDescriptionLength - 1
            : MaxDescriptionLength;

        return description[..length];
    }
}
