using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Discord.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DiscordController(
    IDiscordGatewayStatus gatewayService,
    ILogger<DiscordController> logger
) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<DiscordOperationResult<object>> GetStatus()
    {
        var isConnected = gatewayService.IsConnected;
        return Ok(
            DiscordOperationResult<object>.Ok("Status retrieved", new { IsConnected = isConnected })
        );
    }

    [HttpPost("send")]
    public async Task<ActionResult<DiscordOperationResult>> SendMessage(
        [FromQuery] ulong channelId,
        [FromQuery] string message,
        CancellationToken cancellationToken = default
    )
    {
        var result = await gatewayService.SendMessageAsync(channelId, message, cancellationToken);

        if (!result)
        {
            logger.LogWarning(
                "SendMessage failed for channel {ChannelId}: {Message}",
                channelId,
                result.Message
            );
        }

        return Ok(result);
    }
}
