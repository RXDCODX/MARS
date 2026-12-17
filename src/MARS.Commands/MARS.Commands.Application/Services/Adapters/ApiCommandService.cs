using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Application.Services.Adapters;

[ExcludeFromCodeCoverage]
public class ApiCommandService(
    ICommandService commandService,
    IBusinessActivityLogger businessActivity,
    ILogger<ApiCommandService> logger
) : PlatformCommandServiceBase<string>
{
    public override Entitys.Platform Platform => Entitys.Platform.Api;

    protected override int DefaultMaxResponseLength => 10000;

    public override char[] CommandPrefixes => ['/', '!'];

    public override IEnumerable<string> UserCommands =>
        commandService.GetUserCommands(Entitys.Platform.Api);

    public override IEnumerable<string> AdminCommands =>
        commandService.GetAdminCommands(Entitys.Platform.Api);

    /// <summary>
    /// Право на выполнение админ-команд через HTTP API определяется ключом
    /// межсервисной аутентификации и передаётся явным параметром <c>isAdmin</c>
    /// в <see cref="ExecuteCommandAsync"/>. Предикат оставлен для совместимости
    /// базового адаптера платформы.
    /// </summary>
    public override Func<string, bool> IsAdmin => _ => true;

    public async Task<CommandResult> ExecuteCommandAsync(
        string commandName,
        string input,
        bool isAdmin = false,
        CancellationToken cancellationToken = default
    )
    {
        var result = CommandResult.Fail(
            $"Команда '{commandName}' не найдена. Используйте /commands для списка доступных команд.",
            CommandErrorCode.UnknownCommand
        );

        if (!string.IsNullOrWhiteSpace(commandName))
        {
            try
            {
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "command",
                        Action = "command-requested",
                        Outcome = BusinessActivityOutcome.Accepted,
                        ActorType = "service",
                        Platform = Entitys.Platform.Api.ToString(),
                        SubjectType = "command",
                        SubjectId = commandName,
                        Summary = $"команда {commandName} запрошена через API",
                    }
                );

                var execution = await commandService.ExecuteCommandAsync(
                    commandName,
                    input,
                    Entitys.Platform.Api,
                    isAdmin: isAdmin,
                    cancellationToken: cancellationToken
                );

                var validated = ValidateResponse(execution.Text);

                result = execution with { Text = validated };

                logger.LogInformation(
                    "Команда '{CommandName}' выполнена через API с результатом: {Result}",
                    commandName,
                    validated.Length > 100
                        ? string.Concat(validated.AsSpan(0, 100), "...")
                        : validated
                );
            }
            catch (ArgumentException ex)
            {
                logger.LogWarning(ex, "Ошибка параметров для команды '{CommandName}'", commandName);
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "command",
                        Action = "command-failed",
                        Outcome = BusinessActivityOutcome.Rejected,
                        ActorType = "service",
                        Platform = Entitys.Platform.Api.ToString(),
                        SubjectType = "command",
                        SubjectId = commandName,
                        Summary = $"команда {commandName} отклонена: неверные параметры",
                    }
                );
                result = CommandResult.Fail(
                    $"Ошибка параметров: {ex.Message}",
                    CommandErrorCode.BadArguments
                );
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Ошибка при выполнении команды '{CommandName}' через API",
                    commandName
                );
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "command",
                        Action = "command-failed",
                        Outcome = BusinessActivityOutcome.Failed,
                        ActorType = "service",
                        Platform = Entitys.Platform.Api.ToString(),
                        SubjectType = "command",
                        SubjectId = commandName,
                        Summary = $"команда {commandName} завершилась ошибкой через API",
                        Level = BusinessActivityLevel.Error,
                    },
                    ex
                );
                result = CommandResult.Fail(
                    $"Ошибка при выполнении команды '{commandName}': {ex.Message}",
                    CommandErrorCode.Failed
                );
            }
        }

        return result;
    }

    public bool IsAdminCommand(string commandName)
    {
        return commandService.IsAdminCommand(commandName);
    }

    public virtual bool IsCommandAvailable(string commandName)
    {
        return commandService.IsCommandAvailable(commandName, Entitys.Platform.Api);
    }

    public override string ValidateResponse(string response)
    {
        if (string.IsNullOrEmpty(response))
        {
            return response;
        }

        var maxLength = GetMaxResponseLength();

        if (response.Length <= maxLength)
        {
            return response;
        }

        var truncated = response.Substring(0, maxLength - 10);
        return truncated + "\n\n[Ответ обрезан...]";
    }

    public string[] GetUserCommands(Entitys.Platform platforms)
    {
        return commandService.GetUserCommands(platforms);
    }

    public string[] GetAdminCommands(Entitys.Platform platforms)
    {
        return commandService.GetAdminCommands(platforms);
    }

    public CommandParameterInfo[]? GetCommandParameters(string commandName)
    {
        return commandService.GetCommandParameters(commandName);
    }

    /// <summary>
    /// Фильтр по платформе обязан быть битовым: <c>Platform</c> — это
    /// <see cref="FlagsAttribute"/>, и команда, объявленная сразу для Twitch и
    /// API, лежит в массиве как агрегат <c>4 | 1</c>. Проверка
    /// <c>AvailablePlatforms.Contains(platform)</c> такой агрегат не находила,
    /// а жёстко зашитая платформа вместо аргумента отдавала Twitch-аудитории
    /// Discord-команды.
    /// </summary>
    public BaseCommand[] GetUserCommandsInfo(Entitys.Platform platform)
    {
        return commandService
            .GetUserCommandsInfo()
            .Where(e => e.IsAvailableOnPlatform(platform))
            .ToArray();
    }

    public BaseCommand[] GetAdminCommandsInfo(Entitys.Platform platform)
    {
        return commandService
            .GetAdminCommandsInfo()
            .Where(e => e.IsAvailableOnPlatform(platform))
            .ToArray();
    }
}
