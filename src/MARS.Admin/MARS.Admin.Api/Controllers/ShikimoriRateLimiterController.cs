using MARS.Admin.Api.Contracts;
using MARS.Admin.Application.Services;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shikimori.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Admin.Api.Controllers;

/// <summary>
/// Контроллер для мониторинга состояния рейт лимитера Shikimori API
/// </summary>
[ApiController]
[Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
[Route("api/[controller]")]
public class ShikimoriRateLimiterController(
    IShikimoriRateLimiterService shikimoriService,
    ILogger<ShikimoriRateLimiterController> logger
) : ControllerBase
{
    /// <summary>
    /// Получает информацию о текущем состоянии рейт лимитера
    /// </summary>
    [HttpGet("info")]
    public async Task<
        ActionResult<AdminOperationResult<ShikimoriRateLimiterInfo?>>
    > GetRateLimiterInfo(CancellationToken cancellationToken = default)
    {
        ActionResult<AdminOperationResult<ShikimoriRateLimiterInfo?>> result;

        try
        {
            var info = await shikimoriService.GetRateLimiterInfoAsync(cancellationToken);

            result = info is null
                ? Ok(
                    AdminOperationResult<ShikimoriRateLimiterInfo?>.Bad(
                        "MARS.Shikimori недоступен",
                        null
                    )
                )
                : Ok(
                    AdminOperationResult<ShikimoriRateLimiterInfo?>.Ok(
                        "Информация о рейт лимитере получена",
                        info
                    )
                );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении информации о рейт лимитере");
            result = Ok(
                AdminOperationResult<ShikimoriRateLimiterInfo?>.Bad(
                    "Ошибка при получении информации о рейт лимитере",
                    null
                )
            );
        }

        return result;
    }
}
