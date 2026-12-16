using System.Text;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.TekkenFrameData;
using MARS.Commands.Domain.Entities;

namespace MARS.Commands.Application.Services.Entitys.Commands;

internal static class TekkenFrameDataCommandText
{
    public static string JoinQuery(Dictionary<string, object> parameters)
    {
        var character = ReadString(parameters, "character");
        var move = ReadString(parameters, "move");

        return string.IsNullOrWhiteSpace(character) || string.IsNullOrWhiteSpace(move)
            ? string.Empty
            : $"{character} {move}";
    }

    public static CommandResult ToCommandResult(
        TekkenFrameDataLookupResult result,
        bool full,
        string commandName
    )
    {
        if (
            result.Status == TekkenFrameDataLookupStatus.Found
            && result is { Character: not null, Move: not null }
        )
        {
            var text = full
                ? FormatFull(result.Character, result.Move)
                : FormatShort(result.Character, result.Move);

            return CommandResult.Ok(text);
        }

        return result.Status switch
        {
            TekkenFrameDataLookupStatus.BadArguments => CommandResult.Fail(
                $"Необходимо указать персонажа и удар. Пример: !{commandName} devil jin 1+2",
                CommandErrorCode.BadArguments
            ),
            TekkenFrameDataLookupStatus.CharacterNotFound => CommandResult.Fail(
                "Персонаж не найден в фреймдате Tekken 8.",
                CommandErrorCode.BadArguments
            ),
            TekkenFrameDataLookupStatus.MoveNotFound => CommandResult.Fail(
                result.Character is null
                    ? "Удар не найден в фреймдате Tekken 8."
                    : $"Удар не найден у персонажа {result.Character.Name}. Проверьте запись команды.",
                CommandErrorCode.BadArguments
            ),
            _ => CommandResult.Fail(
                "Не удалось получить фреймдату Tekken 8. Попробуйте позже.",
                CommandErrorCode.TargetUnreachable
            ),
        };
    }

    public static string FormatShort(TekkenCharacter character, TekkenMove move)
    {
        var line =
            $"✅ {character.Name} > {move.Command} ✅ "
            + $"Старт: {Display(move.StartUpFrame)} | "
            + $"Блок: {Display(move.BlockFrame)} | "
            + $"Хит: {Display(move.HitFrame)} | "
            + $"CH: {Display(move.CounterHitFrame)} | "
            + $"Уровень: {Display(move.HitLevel)} | "
            + $"Урон: {Display(move.Damage)}";

        if (!string.IsNullOrWhiteSpace(move.StanceCode))
        {
            line += $" | Стойка: {move.StanceName} ({move.StanceCode})";
        }

        var tags = ShortTags(move);

        if (tags.Count > 0)
        {
            line += $" | Теги: {string.Join(", ", tags)}";
        }

        return line;
    }

    public static string FormatFull(TekkenCharacter character, TekkenMove move)
    {
        var builder = new StringBuilder();
        AppendSection(builder, "🎭 Character 🎭", character.Name);

        builder.AppendLine();
        builder.AppendLine("///////////////////////////////");
        builder.AppendLine();

        AppendSection(builder, "🔡 Input 🔡", move.Command);

        if (!string.IsNullOrWhiteSpace(move.Name))
        {
            builder.AppendLine();
            AppendSection(builder, "🏷 Name 🏷", move.Name);
        }

        AppendSection(builder, "🚀 Startup 🚀", Display(move.StartUpFrame));
        AppendSection(builder, "🏁 Block frame 🏁", Display(move.BlockFrame));
        AppendSection(builder, "🎯 Hit frame 🎯", Display(move.HitFrame));
        AppendSection(builder, "🤝 Counter hit frame 🤝", Display(move.CounterHitFrame));
        AppendSection(builder, "⏪ Recovery ⏪", Display(move.Recovery));

        builder.AppendLine();
        builder.AppendLine("///////////////////////////////");
        builder.AppendLine();

        AppendSection(builder, "📊 Hit Level 📊", Display(move.HitLevel));
        AppendSection(builder, "💥 Damage 💥", Display(move.Damage));

        var stance = string.IsNullOrWhiteSpace(move.StanceCode)
            ? "—"
            : $"{move.StanceName} ({move.StanceCode})";
        AppendSection(builder, "🧍 Stance 🧍", stance);

        var tags = FullTags(move);
        AppendSection(builder, "🏷 Tags 🏷", tags.Count > 0 ? string.Join(", ", tags) : "—");

        if (move.Notes is { Length: > 0 })
        {
            AppendSection(builder, "📝 Notes 📝", string.Join(Environment.NewLine, move.Notes));
        }

        if (!string.IsNullOrWhiteSpace(move.VideoUrl))
        {
            AppendSection(builder, "🔗 Okizeme 🔗", move.VideoUrl);
        }

        return builder.ToString().TrimEnd();
    }

    private static List<string> ShortTags(TekkenMove move)
    {
        var tags = new List<string>();

        if (move.HeatEngage)
        {
            tags.Add("Heat Engager");
        }

        if (move.Tornado)
        {
            tags.Add("Tornado");
        }

        if (move.HeatSmash)
        {
            tags.Add("Heat Smash");
        }

        if (move.PowerCrush)
        {
            tags.Add("Power Crush");
        }

        if (move.HeatBurst)
        {
            tags.Add("Heat Burst");
        }

        if (move.Homing)
        {
            tags.Add("Homing");
        }

        if (move.Throw)
        {
            tags.Add("Throw");
        }

        return tags;
    }

    private static List<string> FullTags(TekkenMove move)
    {
        var tags = new List<string>();

        if (move.Tornado)
        {
            tags.Add("Tornado");
        }

        if (move.HeatEngage)
        {
            tags.Add("Heat Engage");
        }

        if (move.HeatSmash)
        {
            tags.Add("Heat Smash");
        }

        if (move.PowerCrush)
        {
            tags.Add("Power Crush");
        }

        if (move.HeatBurst)
        {
            tags.Add("Heat Burst");
        }

        if (move.Homing)
        {
            tags.Add("Homing");
        }

        if (move.RequiresHeat)
        {
            tags.Add("Heat");
        }

        if (move.Throw)
        {
            tags.Add("Throw");
        }

        return tags;
    }

    private static void AppendSection(StringBuilder builder, string title, string value)
    {
        builder.AppendLine(title);
        builder.AppendLine(value);
        builder.AppendLine();
    }

    private static string Display(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value;

    private static string ReadString(Dictionary<string, object> parameters, string key) =>
        parameters.TryGetValue(key, out var value)
            ? value?.ToString()?.Trim() ?? string.Empty
            : string.Empty;
}
