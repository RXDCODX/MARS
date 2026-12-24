using MARS.Discord.Api.Models;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Discord.Api.Controllers;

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
        var gatewayStatus =
            gatewayService.GetGatewayStatus()
            ?? new DiscordGatewayStatusSnapshot(
                DiscordGatewayConnectionState.Disconnected,
                gatewayService.IsConnected,
                null,
                null,
                null,
                null,
                null,
                null,
                0,
                null
            );
        var status = new DiscordStatusResponse(
            gatewayStatus.IsConnected, // было IsConnected шлюза; сохраняем имя и смысл поля
            relayService.GetStatus()
        )
        {
            State = gatewayStatus.State,
            LastConnectedAtUtc = gatewayStatus.LastConnectedAtUtc,
            LastDisconnectedAtUtc = gatewayStatus.LastDisconnectedAtUtc,
            DisconnectReason = gatewayStatus.LastDisconnectReason,
            LastError = gatewayStatus.LastError,
            LastHeartbeatAtUtc = gatewayStatus.LastHeartbeatAtUtc,
            LastHeartbeatLatencyMs = gatewayStatus.LastHeartbeatLatencyMs,
            ReconnectAttempts = gatewayStatus.ReconnectAttempts,
            NextReconnectAtUtc = gatewayStatus.NextReconnectAtUtc,
        };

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
