using MARS.Shared.Constants.Steam;
using MARS.Shared.Kernel;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace MARS.Steam.Api.Controllers;

/// <summary>
/// Управление детектом лобби: аккаунт Steam, стримеры, цели и состояние.
/// </summary>
/// <remarks>
/// Ключ сервиса прокидывает Gateway — как в MARS.Admin. Без ключа схема
/// fail-closed: ни один эндпоинт не откроется.
/// </remarks>
[ApiController]
[Authorize(Policy = SteamApiPolicies.ServiceApiKey)]
[Route("api/[controller]")]
public class SteamController(
    SteamSettingsService settings,
    ISteamLoginSession login,
    ISteamStatusService status,
    ILogger<SteamController> logger
) : ControllerBase
{
    [HttpGet("account")]
    public async Task<ActionResult<OperationResult<SteamAccountDto?>>> GetAccount(
        CancellationToken cancellationToken = default
    )
    {
        var account = await settings.GetAccountAsync(cancellationToken);

        return Ok(OperationResult<SteamAccountDto?>.Ok(account));
    }

    [HttpPost("account/qr")]
    public async Task<ActionResult<OperationResult<SteamQrStartDto>>> StartQr(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            return Ok(
                OperationResult<SteamQrStartDto>.Ok(await login.StartQrAsync(cancellationToken))
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось начать вход в Steam по QR-коду");

            return Ok(OperationResult<SteamQrStartDto>.Fail("Не удалось начать вход по QR-коду."));
        }
    }

    [HttpPost("account/qr/poll")]
    public async Task<ActionResult<OperationResult<SteamLoginStatusDto>>> PollQr(
        CancellationToken cancellationToken = default
    )
    {
        var result = await login.PollQrAsync(cancellationToken);

        return Ok(OperationResult<SteamLoginStatusDto>.Ok(result));
    }

    /// <summary>
    /// Вход в Steam по логину и паролю.
    /// </summary>
    /// <remarks>
    /// Предупреждение: эндпоинт принимает пароль Steam и доступен через Gateway
    /// по сервисному ключу, поэтому вызывать его можно только из доверенной
    /// сети (панель внутри контура). Пользовательской аутентификации в системе
    /// нет. Тело запроса не логируется ни здесь, ни в сервисе входа, а ответы
    /// об отказе не содержат ни логина, ни пароля.
    /// </remarks>
    [HttpPost("account/credentials")]
    public async Task<ActionResult<OperationResult<SteamLoginStatusDto>>> LogIn(
        [FromBody] SteamCredentialsRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Ok(OperationResult<SteamLoginStatusDto>.Fail("Логин и пароль обязательны."));
        }

        try
        {
            return Ok(
                OperationResult<SteamLoginStatusDto>.Ok(
                    await login.LogInAsync(request, cancellationToken)
                )
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось войти в Steam по логину и паролю");

            return Ok(OperationResult<SteamLoginStatusDto>.Fail("Вход в Steam не выполнен."));
        }
    }

    [HttpDelete("account")]
    public async Task<ActionResult<OperationResult>> DeleteAccount(
        CancellationToken cancellationToken = default
    )
    {
        await settings.DeleteAccountAsync(cancellationToken);

        return Ok(OperationResult.Ok());
    }

    [HttpPost("resolve")]
    public async Task<ActionResult<OperationResult<string>>> Resolve(
        [FromBody] SteamResolveRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var result = await settings.ResolveAsync(request.Input, cancellationToken);

        return Ok(result);
    }

    [HttpGet("streamers")]
    public async Task<ActionResult<OperationResult<IReadOnlyList<SteamStreamerDto>>>> GetStreamers(
        CancellationToken cancellationToken = default
    )
    {
        var streamers = await settings.GetStreamersAsync(cancellationToken);

        return Ok(OperationResult<IReadOnlyList<SteamStreamerDto>>.Ok(streamers));
    }

    [HttpPost("streamers")]
    public async Task<ActionResult<OperationResult<SteamStreamerDto>>> CreateStreamer(
        [FromBody] SteamStreamerRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var result = await settings.CreateStreamerAsync(request, cancellationToken);

        return Ok(result);
    }

    [HttpPut("streamers/{id:long}")]
    public async Task<ActionResult<OperationResult<SteamStreamerDto>>> UpdateStreamer(
        long id,
        [FromBody] SteamStreamerRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var result = await settings.UpdateStreamerAsync(id, request, cancellationToken);

        return Ok(result);
    }

    [HttpDelete("streamers/{id:long}")]
    public async Task<ActionResult<OperationResult>> DeleteStreamer(
        long id,
        CancellationToken cancellationToken = default
    )
    {
        var result = await settings.DeleteStreamerAsync(id, cancellationToken);

        return Ok(result);
    }

    [HttpPost("streamers/{id:long}/targets")]
    public async Task<ActionResult<OperationResult<SteamTargetDto>>> CreateTarget(
        long id,
        [FromBody] SteamTargetRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var result = await settings.CreateTargetAsync(id, request, cancellationToken);

        return Ok(result);
    }

    [HttpPut("targets/{id:long}")]
    public async Task<ActionResult<OperationResult<SteamTargetDto>>> UpdateTarget(
        long id,
        [FromBody] SteamTargetRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var result = await settings.UpdateTargetAsync(id, request, cancellationToken);

        return Ok(result);
    }

    [HttpDelete("targets/{id:long}")]
    public async Task<ActionResult<OperationResult>> DeleteTarget(
        long id,
        CancellationToken cancellationToken = default
    )
    {
        var result = await settings.DeleteTargetAsync(id, cancellationToken);

        return Ok(result);
    }

    [HttpPost("targets/{id:long}/invite-friend")]
    public async Task<ActionResult<OperationResult<string>>> InviteFriend(
        long id,
        CancellationToken cancellationToken = default
    )
    {
        var result = await settings.InviteTargetAsync(id, cancellationToken);

        return Ok(result);
    }

    [HttpGet("state")]
    public async Task<ActionResult<OperationResult<IReadOnlyList<SteamTargetStateDto>>>> GetState(
        CancellationToken cancellationToken = default
    )
    {
        var states = await status.GetTargetStatesAsync(cancellationToken);

        return Ok(OperationResult<IReadOnlyList<SteamTargetStateDto>>.Ok(states));
    }

    [HttpGet("settings")]
    public async Task<ActionResult<OperationResult<SteamSettingsDto>>> GetSettings(
        CancellationToken cancellationToken = default
    )
    {
        var result = await settings.GetSettingsAsync(cancellationToken);

        return Ok(OperationResult<SteamSettingsDto>.Ok(result));
    }

    [HttpPut("settings")]
    public async Task<ActionResult<OperationResult<SteamSettingsDto>>> UpdateSettings(
        [FromBody] SteamSettingsRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (request?.ForwardLobbyInvites is not bool forwardLobbyInvites)
        {
            return Ok(
                OperationResult<SteamSettingsDto>.Fail("Не указано поле forwardLobbyInvites.")
            );
        }

        var result = await settings.UpdateSettingsAsync(
            new SteamSettingsRequest(forwardLobbyInvites),
            cancellationToken
        );

        return Ok(OperationResult<SteamSettingsDto>.Ok(result));
    }
}
