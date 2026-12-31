using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.MediaStorage.Models;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Kernel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Api.Controllers;

/// <summary>
/// Запускает медиа-алерт в оверлее <c>/pyroalerts</c>.
/// </summary>
[ApiController]
[Route("api/Alerts/media-alerts")]
public class MediaAlertsController(
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    ILogger<MediaAlertsController> logger
) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<OperationResult>> Post(
        [FromBody] MediaInfo? media,
        CancellationToken cancellationToken
    )
    {
        if (media is null)
        {
            return Ok(OperationResult.Fail("Медиа не передано"));
        }

        if (media.FileInfo is null || string.IsNullOrWhiteSpace(media.FileInfo.FilePath))
        {
            return Ok(OperationResult.Fail("У медиа не указан путь к файлу"));
        }

        try
        {
            await hubContext.Clients.All.Alert(new AlertEvent { Media = new MediaDto(media) });
            return Ok(OperationResult.Ok());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send media alert to overlay");
            return Ok(OperationResult.Fail("Не удалось отправить алерт в оверлей"));
        }
    }
}
