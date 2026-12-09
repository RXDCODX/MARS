using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Discord.Api.Controllers;

/// <summary>
/// Состояние Discord: шлюз и релей TTS в голосовой канал.
/// </summary>
public sealed record DiscordStatusResponse(bool IsConnected, TtsRelayStatus TtsRelay);

[ApiController]
[Route("api/[controller]")]
public class DiscordController(
    IDiscordGatewayStatus gatewayService,
    IDiscordTtsVoiceRelayService relayService,
    ILogger<DiscordController> logger
) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<DiscordOperationResult<DiscordStatusResponse>> GetStatus()
    {
        var status = new DiscordStatusResponse(
            gatewayService.IsConnected,
            relayService.GetStatus()
        );

        return Ok(DiscordOperationResult<DiscordStatusResponse>.Ok("Status retrieved", status));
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
