using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MARS.Commands.Application.Services.Entitys;

[ExcludeFromCodeCoverage]
public abstract class BaseCommand
{
    public abstract string CommandName { get; }
    public abstract string Description { get; }
    public abstract bool IsAdminCommand { get; }

    public virtual Platform[] AvailablePlatforms =>
        [Platform.Telegram, Platform.Api, Platform.Discord, Platform.Vk, Platform.Twitch];

    public virtual string[] Aliases => [];

    public virtual CommandParameterInfo[] Parameters => [];

    public virtual CommandVisibility Visibility => CommandVisibility.All;

    public virtual bool SupportsInline => false;

    public virtual bool SupportsMediaInline => false;

    /// <summary>
    /// Команда принимает durable async-выполнение через execution ledger/outbox.
    /// </summary>
    public virtual bool IsDurable => false;

    public virtual string? InlinePreviewUrl => null;

    public virtual string InlineTitle => CommandName;

    public virtual string InlineDescription => Description;

    public abstract Task<CommandResult> ExecuteAsync(
        Dictionary<string, object> parameters,
        Platform platform = Platform.None,
        CancellationToken cancellationToken = default
    );

    public virtual Dictionary<string, object> ParseParameters(string input)
    {
        var parameters = new Dictionary<string, object>();
        var commandParameters = Parameters;

        if (string.IsNullOrWhiteSpace(input))
        {
            foreach (
                var param in commandParameters.Where(p =>
                    p is { Required: false, DefaultValue: not null }
                )
            )
            {
                parameters[param.Name] = ConvertValue(param.DefaultValue!, param);
            }
            return parameters;
        }

        var parts = ParseParametersWithQuotes(input);
        var currentIndex = 0;

        foreach (var param in commandParameters)
        {
            if (currentIndex >= parts.Length)
            {
                if (param.Required)
                {
                    throw new CommandParameterException(
                        $"Не хватает параметра '{param.Name}'.{BuildUsageSuffix()}"
                    );
                }
                if (param.DefaultValue != null)
                {
                    parameters[param.Name] = ConvertValue(param.DefaultValue, param);
                }
                continue;
            }

            if (
                param.Type == CommandParameterType.String
                && param == commandParameters.Last()
                && currentIndex < parts.Length - 1
            )
            {
                var remainingParts = parts.Skip(currentIndex);
                parameters[param.Name] = string.Join(" ", remainingParts);
                break;
            }

            parameters[param.Name] = ConvertValue(parts[currentIndex], param);
            currentIndex++;
        }

        return parameters;
    }

    public static string[] ParseParametersWithQuotes(string input)
    {
        var result = new List<string>();
        var currentPart = new System.Text.StringBuilder();
        var inQuotes = false;
        char? quoteChar = null;
        var i = 0;

        while (i < input.Length)
        {
            var currentChar = input[i];

            if (!inQuotes)
            {
                if (currentChar == '"' || currentChar == '\'')
                {
                    inQuotes = true;
                    quoteChar = currentChar;
                }
                else if (char.IsWhiteSpace(currentChar))
                {
                    if (currentPart.Length > 0)
                    {
                        result.Add(currentPart.ToString());
                        currentPart.Clear();
                    }
                }
                else
                {
                    currentPart.Append(currentChar);
                }
            }
            else
            {
                if (currentChar == quoteChar)
                {
                    if (i + 1 < input.Length && input[i + 1] == quoteChar)
                    {
                        currentPart.Append(quoteChar);
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                        quoteChar = null;
                        result.Add(currentPart.ToString());
                        currentPart.Clear();
                    }
                }
                else if (currentChar == '\\' && i + 1 < input.Length)
                {
                    var nextChar = input[i + 1];
                    if (nextChar == '\\' || nextChar == '"' || nextChar == '\'')
                    {
                        currentPart.Append(nextChar);
                        i++;
                    }
                    else
                    {
                        currentPart.Append(currentChar);
                    }
                }
                else
                {
                    currentPart.Append(currentChar);
                }
            }

            i++;
        }

        if (currentPart.Length > 0)
        {
            result.Add(currentPart.ToString());
        }

        return result.ToArray();
    }

    public virtual CommandParameterInfo[] GetParameterInfo()
    {
        return Parameters;
    }

    public virtual Platform[] GetAvailablePlatforms()
    {
        return AvailablePlatforms;
    }

    public virtual bool IsAvailableOnPlatform(Platform platform)
    {
        var mask = GetAvailablePlatforms().Aggregate(Platform.None, (mask, value) => mask | value);

        // Platform объявлен как [Flags], поэтому сравнение обязано быть битовым.
        // Через Enumerable.Contains агрегат вида Platform.Twitch | Platform.Discord
        // не совпадал ни с одним отдельным значением.
        //
        // Запрошенная маска читается как «или»: команда подходит, если она
        // объявлена хотя бы под одной из названных платформ. Сравнение «маска
        // команды покрывает маску запроса» для одиночной платформы выглядит
        // так же, но ломало два вызова: Platform.All требовал от команды VK и
        // Discord, и /api/Commands/user/All отдавал пустой список.
        return platform != Platform.None && (mask & platform) != Platform.None;
    }

    public virtual bool IsVisibleIn(CommandVisibility visibility)
    {
        return (Visibility & visibility) != 0;
    }

    private object ConvertValue(string value, CommandParameterInfo param)
    {
        // Ветка _ => value убрана вместе со строковым типом: она молча отдавала
        // строку для всего, чего не знала, и «да» в bool читалось как false.
        try
        {
            return param.Type switch
            {
                CommandParameterType.Int => int.Parse(value, CultureInfo.InvariantCulture),
                CommandParameterType.Long => long.Parse(value, CultureInfo.InvariantCulture),
                CommandParameterType.Double => double.Parse(value, CultureInfo.InvariantCulture),
                CommandParameterType.Bool => bool.Parse(value),
                _ => value,
            };
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw new CommandParameterException(
                $"Параметр '{param.Name}' должен быть {ExpectedTypeName(param.Type)}.{BuildUsageSuffix()}"
            );
        }
    }

    private static string ExpectedTypeName(CommandParameterType type) =>
        type switch
        {
            CommandParameterType.Int or CommandParameterType.Long => "целым числом",
            CommandParameterType.Double => "числом",
            CommandParameterType.Bool => "true или false",
            _ => "строкой",
        };

    private string BuildUsageSuffix()
    {
        var required = Parameters.Where(p => p.Required).Select(p => $"<{p.Name}>").ToArray();

        return required.Length == 0
            ? string.Empty
            : $" Использование: {CommandName} {string.Join(" ", required)}";
    }
}
