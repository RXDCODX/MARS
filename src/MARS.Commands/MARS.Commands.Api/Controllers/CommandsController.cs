using System.Diagnostics.CodeAnalysis;
using MARS.Commands.Application.Services;
using MARS.Commands.Application.Services.Adapters;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Web.AspNetCore.Authentication;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Kernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace MARS.Commands.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[ExcludeFromCodeCoverage]
public class CommandsController(
    ICommandService commandService,
    ApiCommandService apiCommandService,
    ILogger<CommandsController> logger,
    IOptions<ServiceAuthOptions> serviceAuthOptions
) : ControllerBase
{
    [HttpGet("user")]
    public ActionResult<OperationResult<string[]>> GetUserCommands(
        CancellationToken cancellationToken = default
    )
    {
        var commands = commandService.GetUserCommands(true, cancellationToken);
        return Ok(OperationResult<string[]>.Ok(commands));
    }

    [HttpGet("admin")]
    public ActionResult<OperationResult<string[]>> GetAdminCommands(
        CancellationToken cancellationToken = default
    )
    {
        var commands = commandService.GetAdminCommands(true, cancellationToken);
        return Ok(OperationResult<string[]>.Ok(commands));
    }

    [HttpGet("user/{platform}")]
    public ActionResult<OperationResult<string[]>> GetUserCommandsByPlatform(
        MARS.Commands.Application.Services.Entitys.Platform platform,
        CancellationToken cancellationToken = default
    )
    {
        var commands = commandService.GetUserCommands(platform, true, cancellationToken);
        return Ok(OperationResult<string[]>.Ok(commands));
    }

    [HttpGet("admin/{platform}")]
    public ActionResult<OperationResult<string[]>> GetAdminCommandsByPlatform(
        MARS.Commands.Application.Services.Entitys.Platform platform,
        CancellationToken cancellationToken = default
    )
    {
        var commands = commandService.GetAdminCommands(platform, true, cancellationToken);
        return Ok(OperationResult<string[]>.Ok(commands));
    }

    /// <summary>
    /// Пользовательские команды вместе с описанием.
    /// </summary>
    /// <remarks>
    /// Маршрут нужен клиенту, а не «на всякий случай»: страница команд и экран
    /// очереди звуковых запросов зовут именно его, потому что форма пути взята
    /// сгенерированным клиентом из монолита. Без маршрута обе страницы получали
    /// 404 и были пустыми на живом стенде.
    /// <para>
    /// Данные берутся из <see cref="ApiCommandService"/>, где та же выборка по
    /// платформе уже есть: править клиент под более короткий путь значило бы
    /// чинить отсутствующий маршрут переименованием на стороне сервиса.
    /// </para>
    /// </remarks>
    [HttpGet("user/platform/{platform}/info")]
    public ActionResult<OperationResult<BaseCommand[]>> GetUserCommandsInfoByPlatform(
        MARS.Commands.Application.Services.Entitys.Platform platform,
        CancellationToken cancellationToken = default
    )
    {
        var commands = apiCommandService.GetUserCommandsInfo(platform);
        return Ok(OperationResult<BaseCommand[]>.Ok(commands));
    }

    /// <summary>
    /// Административные команды вместе с описанием.
    /// </summary>
    /// <inheritdoc cref="GetUserCommandsInfoByPlatform" path="/remarks" />
    [HttpGet("admin/platform/{platform}/info")]
    public ActionResult<OperationResult<BaseCommand[]>> GetAdminCommandsInfoByPlatform(
        MARS.Commands.Application.Services.Entitys.Platform platform,
        CancellationToken cancellationToken = default
    )
    {
        var commands = apiCommandService.GetAdminCommandsInfo(platform);
        return Ok(OperationResult<BaseCommand[]>.Ok(commands));
    }

    [HttpGet("{commandName}/parameters")]
    public ActionResult<OperationResult<CommandParameterInfo[]>> GetCommandParameters(
        string commandName,
        CancellationToken cancellationToken = default
    )
    {
        var parameters = commandService.GetCommandParameters(commandName, cancellationToken);
        if (parameters is null)
        {
            return Ok(
                OperationResult<CommandParameterInfo[]>.Fail($"Команда '{commandName}' не найдена.")
            );
        }

        return Ok(OperationResult<CommandParameterInfo[]>.Ok(parameters));
    }

    /// <summary>
    /// Выполнение команды открыто анонимно, но административные команды
    /// разрешены только при верном ключе межсервисной аутентификации в заголовке
    /// <c>X-Api-Key</c> (или <c>Api-Key</c>). Без ключа или с неверным ключом
    /// вызывающий остаётся анонимным и получает бизнес-отказ <c>NotAllowed</c>,
    /// а не 401.
    /// <para>
    /// Возвращает структуру, а не строку: код ошибки должен быть виден вызывающему.
    /// Бизнес-ошибка команды — это <c>Ok</c> с <c>Success = false</c> внутри
    /// результата, потому что HTTP-запрос был обработан.
    /// </para>
    /// </summary>
    [HttpPost("{commandName}/execute")]
    public async Task<ActionResult<OperationResult<CommandResult>>> ExecuteCommand(
        string commandName,
        [FromBody] string input,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<CommandResult>> result;

        try
        {
            var settings = serviceAuthOptions.Value;
            var providedKey = ServiceApiKeyValidator.ReadProvidedKey(Request, settings);
            var isAdmin = ServiceApiKeyValidator.Matches(providedKey, settings);

            var response = await apiCommandService.ExecuteCommandAsync(
                commandName,
                input,
                isAdmin,
                cancellationToken
            );

            result = response.Success
                ? Ok(OperationResult<CommandResult>.Ok(response))
                : Ok(OperationResult<CommandResult>.Fail(response.Text));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error executing command {CommandName}", commandName);
            result = Ok(
                OperationResult<CommandResult>.Fail($"Error executing command: {ex.Message}")
            );
        }

        return result;
    }
}
