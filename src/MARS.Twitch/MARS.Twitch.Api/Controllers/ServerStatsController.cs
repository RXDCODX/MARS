using MARS.Shared.Contracts.Models;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.ServerStats;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Twitch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ServerStatsController(
    ILogger<ServerStatsController> logger,
    IServerStatsSnapshotService snapshotService
) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<OperationResult<ServerStatsResponse>>> GetStats(
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<ServerStatsResponse>> result;
        try
        {
            var stats = await snapshotService.GetSnapshotAsync(cancellationToken);
            result = Ok(OperationResult<ServerStatsResponse>.Ok(stats));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении статистики сервера");
            result = Ok(
                OperationResult<ServerStatsResponse>.Fail("Ошибка при получении статистики сервера")
            );
        }

        return result;
    }
}
