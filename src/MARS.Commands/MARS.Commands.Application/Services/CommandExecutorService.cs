using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using Microsoft.Extensions.Hosting;

namespace MARS.Commands.Application.Services;

[ExcludeFromCodeCoverage]
public class CommandExecutorService(CommandFactory commandFactory)
    : BackgroundService,
        ICommandService
{
    // Счётчики дашборда mars-overview. Meter объявлен здесь, а не через
    // MarsMetrics: тот живёт в Infrastructure.Telemetry, а Application не имеет
    // права ссылаться на Infrastructure. Имя метра начинается с «MARS.» —
    // OpenTelemetryPrometheusBridge забирает такие инструменты сам.
    private static readonly Meter Metrics = new("MARS.Commands", "1.0.0");
    private static readonly Counter<long> CommandsSucceeded = Metrics.CreateCounter<long>(
        "mars.commands.succeeded",
        description: "Commands succeeded"
    );
    private static readonly Counter<long> CommandsFailed = Metrics.CreateCounter<long>(
        "mars.commands.failed",
        description: "Commands failed"
    );
    private static readonly Counter<long> CommandsUnknown = Metrics.CreateCounter<long>(
        "mars.commands.unknown",
        description: "Unknown commands"
    );

    private readonly Dictionary<string, BaseCommand> _commands = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly Dictionary<string, string> _aliases = new(StringComparer.OrdinalIgnoreCase);

    private void RegisterCommand(BaseCommand command)
    {
        _commands[command.CommandName] = command;

        foreach (var alias in command.Aliases)
        {
            _aliases[alias] = command.CommandName;
        }
    }

    public string[] GetUserCommands(
        bool isAddDescription = true,
        CancellationToken cancellationToken = default
    )
    {
        string[] result = [];

        if (_commands.Count > 0)
        {
            result =
            [
                .. _commands
                    .Values.Where(c =>
                        !c.IsAdminCommand && c.IsVisibleIn(CommandVisibility.FullList)
                    )
                    .Select(c =>
                        isAddDescription ? $"{c.CommandName} - {c.Description}" : c.CommandName
                    ),
            ];
        }

        return result;
    }

    public string[] GetAdminCommands(
        bool isAddDescription = true,
        CancellationToken cancellationToken = default
    )
    {
        string[] result = [];

        if (_commands.Count > 0)
        {
            result =
            [
                .. _commands
                    .Values.Where(c =>
                        c.IsAdminCommand && c.IsVisibleIn(CommandVisibility.FullList)
                    )
                    .Select(c =>
                        isAddDescription ? $"{c.CommandName} - {c.Description}" : c.CommandName
                    ),
            ];
        }

        return result;
    }

    public string[] GetUserCommands(
        Entitys.Platform platforms,
        bool isAddDescription = true,
        CancellationToken cancellationToken = default
    )
    {
        string[] result = [];

        if (_commands.Count > 0)
        {
            result =
            [
                .. _commands
                    .Values.Where(c =>
                        !c.IsAdminCommand
                        && c.IsAvailableOnPlatform(platforms)
                        && c.IsVisibleIn(CommandVisibility.FullList)
                    )
                    .Select(c =>
                        isAddDescription ? $"{c.CommandName} - {c.Description}" : c.CommandName
                    ),
            ];
        }

        return result;
    }

    public string[] GetAdminCommands(
        Entitys.Platform platforms,
        bool isAddDescription = true,
        CancellationToken cancellationToken = default
    )
    {
        string[] result = [];

        if (_commands.Count > 0)
        {
            result =
            [
                .. _commands
                    .Values.Where(c =>
                        c.IsAdminCommand
                        && c.IsAvailableOnPlatform(platforms)
                        && c.IsVisibleIn(CommandVisibility.FullList)
                    )
                    .Select(c =>
                        isAddDescription ? $"{c.CommandName} - {c.Description}" : c.CommandName
                    ),
            ];
        }

        return result;
    }

    public CommandParameterInfo[]? GetCommandParameters(
        string commandName,
        CancellationToken cancellationToken = default
    )
    {
        CommandParameterInfo[]? result = null;

        if (!string.IsNullOrWhiteSpace(commandName))
        {
            if (_aliases.TryGetValue(commandName, out var actualCommandName))
            {
                commandName = actualCommandName;
            }

            if (_commands.TryGetValue(commandName, out var command))
            {
                result = command.GetParameterInfo();
            }
        }

        return result;
    }

    public BaseCommand[] GetUserCommandsInfo(
        bool isAddDescription = true,
        CancellationToken cancellationToken = default
    )
    {
        BaseCommand[] result = [];

        if (_commands.Count > 0)
        {
            result = [.. _commands.Values.Where(c => !c.IsAdminCommand)];
        }

        return result;
    }

    public BaseCommand[] GetAdminCommandsInfo(
        bool isAddDescription = true,
        CancellationToken cancellationToken = default
    )
    {
        BaseCommand[] result = [];

        if (_commands.Count > 0)
        {
            result = [.. _commands.Values.Where(c => c.IsAdminCommand)];
        }

        return result;
    }

    public BaseCommand[] GetUserCommandsInfo(
        Entitys.Platform platforms,
        bool isAddDescription = true,
        CancellationToken cancellationToken = default
    )
    {
        BaseCommand[] result = [];

        if (_commands.Count > 0)
        {
            result =
            [
                .. _commands.Values.Where(c =>
                    !c.IsAdminCommand && c.IsAvailableOnPlatform(platforms)
                ),
            ];
        }

        return result;
    }

    public BaseCommand[] GetInlineCommandsInfo(
        Entitys.Platform platforms,
        CancellationToken cancellationToken = default
    )
    {
        BaseCommand[] result = [];

        if (_commands.Count > 0)
        {
            result =
            [
                .. _commands.Values.Where(c =>
                    !c.IsAdminCommand
                    && c.IsAvailableOnPlatform(platforms)
                    && c.IsVisibleIn(CommandVisibility.Inline)
                    && (c.SupportsInline || c.SupportsMediaInline)
                ),
            ];
        }

        return result;
    }

    public BaseCommand[] GetAdminCommandsInfo(
        Entitys.Platform platforms,
        bool isAddDescription = true,
        CancellationToken cancellationToken = default
    )
    {
        BaseCommand[] result = [];

        if (_commands.Count > 0)
        {
            result =
            [
                .. _commands.Values.Where(c =>
                    c.IsAdminCommand && c.IsAvailableOnPlatform(platforms)
                ),
            ];
        }

        return result;
    }

    public bool IsAdminCommand(string commandName, CancellationToken cancellationToken = default)
    {
        var result = false;

        if (!string.IsNullOrWhiteSpace(commandName))
        {
            if (_aliases.TryGetValue(commandName, out var actualCommandName))
            {
                commandName = actualCommandName;
            }

            if (_commands.TryGetValue(commandName, out var command))
            {
                result = IsAdminOnly(command);
            }
        }

        return result;
    }

    public bool IsDurableCommand(string commandName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(commandName))
        {
            return false;
        }

        if (_aliases.TryGetValue(commandName, out var actualCommandName))
        {
            commandName = actualCommandName;
        }

        return _commands.TryGetValue(commandName, out var command) && command.IsDurable;
    }

    /// <summary>
    /// Единственное место, решающее, что команда закрыта правами администратора.
    /// Вызывается и из <see cref="IsAdminCommand"/>, и из гейта в
    /// <c>ExecuteCommandAsync</c>: если бы правило жило в двух местах, то
    /// усложнение вроде whitelist'а в одном из них тихо обошло бы другое.
    /// </summary>
    private static bool IsAdminOnly(BaseCommand command) => command.IsAdminCommand;

    public bool IsCommandAvailable(string commandName, Entitys.Platform platform)
    {
        var result = false;

        if (!string.IsNullOrWhiteSpace(commandName))
        {
            if (_aliases.TryGetValue(commandName, out var actualCommandName))
            {
                commandName = actualCommandName;
            }

            if (_commands.TryGetValue(commandName, out var command))
            {
                result = command.IsAvailableOnPlatform(platform);
            }
        }

        return result;
    }

    public Dictionary<string, object> ParseParameters(string commandName, string input)
    {
        if (string.IsNullOrWhiteSpace(commandName))
        {
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        }

        if (_aliases.TryGetValue(commandName, out var actualCommandName))
        {
            commandName = actualCommandName;
        }

        return _commands.TryGetValue(commandName, out var command)
            ? command.ParseParameters(input)
            : new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<CommandResult> ExecuteCommandAsync(
        string commandName,
        string input,
        Entitys.Platform platform,
        bool isAdmin = false,
        CancellationToken cancellationToken = default
    )
    {
        var result = CommandResult.Fail(
            $"Команда '{commandName}' не найдена. Используйте /commands или /c для списка доступных команд.",
            CommandErrorCode.UnknownCommand
        );

        // Вторая перегрузка считает метрики сама; флаг не даёт посчитать один
        // исход дважды.
        var delegated = false;

        if (!string.IsNullOrWhiteSpace(commandName))
        {
            if (_aliases.TryGetValue(commandName, out var actualCommandName))
            {
                commandName = actualCommandName;
            }

            if (_commands.TryGetValue(commandName, out var command))
            {
                if (!command.IsAvailableOnPlatform(platform))
                {
                    result = CommandResult.Fail(
                        $"Команда '{commandName}' недоступна на текущей платформе.",
                        CommandErrorCode.NotAvailableOnPlatform
                    );
                }
                else if (IsAdminOnly(command) && !isAdmin)
                {
                    // Позиция гейта — как в монолите: после резолва алиаса и
                    // проверки платформы, до разбора параметров и исполнения.
                    // Алиас обязан быть разрешён к этому моменту, иначе
                    // «adhdstart» прошёл бы как пользовательская команда.
                    result = CommandResult.Fail(
                        $"Команда '{commandName}' доступна только администраторам.",
                        CommandErrorCode.NotAllowed
                    );
                }
                else
                {
                    var commandInfo = command.GetParameterInfo();
                    var requiredParams = commandInfo.Where(p => p.Required).ToArray();
                    Dictionary<string, object>? parameters = null;

                    if (string.IsNullOrWhiteSpace(input) && requiredParams.Length > 0)
                    {
                        var missingParam = requiredParams[0];
                        result = CommandResult.Fail(
                            $"Не хватает параметра '{missingParam.Name}'. Использование: {commandName} {string.Join(" ", requiredParams.Select(p => $"<{p.Name}>"))}",
                            CommandErrorCode.BadArguments
                        );
                    }
                    else
                    {
                        try
                        {
                            parameters = command.ParseParameters(input);
                        }
                        catch (CommandParameterException ex)
                        {
                            result = CommandResult.Fail(ex.Message, CommandErrorCode.BadArguments);
                        }
                    }

                    if (parameters is not null)
                    {
                        result = await ExecuteCommandAsync(
                            commandName,
                            parameters,
                            platform,
                            isAdmin,
                            cancellationToken
                        );
                        delegated = true;
                    }
                }
            }
        }

        if (!delegated)
        {
            RecordMetrics(result);
        }

        return result;
    }

    public async Task<CommandResult> ExecuteCommandAsync(
        string commandName,
        Dictionary<string, object> parameters,
        Entitys.Platform platform,
        bool isAdmin = false,
        CancellationToken cancellationToken = default
    )
    {
        var result = CommandResult.Fail(
            $"Команда '{commandName}' не найдена. Используйте /commands или /c для списка доступных команд.",
            CommandErrorCode.UnknownCommand
        );

        if (!string.IsNullOrWhiteSpace(commandName))
        {
            if (_aliases.TryGetValue(commandName, out var actualCommandName))
            {
                commandName = actualCommandName;
            }

            if (_commands.TryGetValue(commandName, out var command))
            {
                if (!command.IsAvailableOnPlatform(platform))
                {
                    result = CommandResult.Fail(
                        $"Команда '{commandName}' недоступна на текущей платформе.",
                        CommandErrorCode.NotAvailableOnPlatform
                    );
                }
                else if (IsAdminOnly(command) && !isAdmin)
                {
                    // Повторная проверка: перегрузка со словарём параметров
                    // вызывается напрямую (gRPC-сервис, тесты) и не проходит
                    // через разбор строки ввода, где гейт стоит выше.
                    result = CommandResult.Fail(
                        $"Команда '{commandName}' доступна только администраторам.",
                        CommandErrorCode.NotAllowed
                    );
                }
                else
                {
                    var commandInfo = command.GetParameterInfo();
                    var requiredParams = commandInfo.Where(p => p.Required).ToArray();

                    if (parameters.Count < requiredParams.Length)
                    {
                        var missingParam = requiredParams[parameters.Count];
                        result = CommandResult.Fail(
                            $"Не хватает параметра '{missingParam.Name}'. Использование: {commandName} {string.Join(" ", requiredParams.Select(p => $"<{p.Name}>"))}",
                            CommandErrorCode.BadArguments
                        );
                    }
                    else
                    {
                        result = await command.ExecuteAsync(
                            parameters,
                            platform,
                            cancellationToken
                        );
                    }
                }
            }
        }

        RecordMetrics(result);

        return result;
    }

    /// <summary>
    /// Счётчики дашборда mars-overview: исход каждой попытки выполнить команду.
    /// Неизвестная команда считается отдельно от проваленного выполнения.
    /// </summary>
    private static void RecordMetrics(CommandResult result)
    {
        if (result.ErrorCode == CommandErrorCode.UnknownCommand)
        {
            CommandsUnknown.Add(1);
        }
        else if (result.Success)
        {
            CommandsSucceeded.Add(1);
        }
        else
        {
            CommandsFailed.Add(1);
        }
    }

    /// <summary>
    /// Наполняет реестр команд. Вызывается из <see cref="StartAsync"/> до
    /// <c>base.StartAsync</c>: <c>BackgroundService</c> запускает
    /// <c>ExecuteAsync</c> сам, но тот возвращает уже завершённую задачу, и хост
    /// стартует с пустым реестром — ни одна команда не находится.
    /// </summary>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        RegisterAllCommands();

        return base.StartAsync(cancellationToken);
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return Task.CompletedTask;
    }

    private void RegisterAllCommands()
    {
        var allCommands = commandFactory.CreateAllCommands();

        foreach (var command in allCommands)
        {
            RegisterCommand(command.Value);
        }
    }
}
