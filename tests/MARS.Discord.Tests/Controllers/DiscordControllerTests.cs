using MARS.Discord.Api.Controllers;
using MARS.Discord.Api.Models;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Discord.Tests.Controllers;

/// <summary>
/// Статус Discord: диагностика gateway пробрасывается в ответ API, а поля
/// прежнего конверта (IsConnected/TtsRelay) остаются на месте.
/// </summary>
public class DiscordControllerTests
{
    [Fact]
    public void StatusExposesGatewayDiagnostics()
    {
        var connectedAt = new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
        var disconnectedAt = connectedAt.AddMinutes(1);
        var heartbeatAt = disconnectedAt.AddSeconds(5);
        var nextReconnectAt = disconnectedAt.AddSeconds(6);
        var gateway = new Mock<IDiscordGatewayStatus>();
        gateway
            .Setup(service => service.GetGatewayStatus())
            .Returns(
                new DiscordGatewayStatusSnapshot(
                    DiscordGatewayConnectionState.Faulted,
                    IsConnected: false,
                    connectedAt,
                    disconnectedAt,
                    "token-unauthorized",
                    "401 Unauthorized",
                    heartbeatAt,
                    42,
                    2,
                    nextReconnectAt
                )
            );
        var relay = new Mock<IDiscordTtsVoiceRelayService>();
        relay
            .Setup(service => service.GetStatus())
            .Returns(new TtsRelayStatus(false, false, true, true, false, false, "401"));
        var controller = new DiscordController(
            gateway.Object,
            relay.Object,
            NullLogger<DiscordController>.Instance
        );

        var result = controller.GetStatus();
        var payload = Assert.IsType<DiscordOperationResult<DiscordStatusResponse>>(
            Assert.IsType<OkObjectResult>(result.Result).Value
        );

        Assert.True(payload.Success);
        var status = Assert.IsType<DiscordStatusResponse>(payload.Data);
        Assert.False(status.IsConnected);
        Assert.NotNull(status.TtsRelay);
        Assert.True(status.TtsRelay.LavalinkConnected);
        Assert.Equal("401", status.TtsRelay.LastError);
        Assert.Equal(DiscordGatewayConnectionState.Faulted, status.State);
        Assert.Equal(connectedAt, status.LastConnectedAtUtc);
        Assert.Equal(disconnectedAt, status.LastDisconnectedAtUtc);
        Assert.Equal("token-unauthorized", status.DisconnectReason);
        Assert.Equal("401 Unauthorized", status.LastError);
        Assert.Equal(heartbeatAt, status.LastHeartbeatAtUtc);
        Assert.Equal(42, status.LastHeartbeatLatencyMs);
        Assert.Equal(2, status.ReconnectAttempts);
        Assert.Equal(nextReconnectAt, status.NextReconnectAtUtc);
    }

    [Fact]
    public void StatusFallsBackWhenGatewaySnapshotIsMissing()
    {
        var gateway = new Mock<IDiscordGatewayStatus>();
        gateway.SetupGet(service => service.IsConnected).Returns(true);
        var relay = new Mock<IDiscordTtsVoiceRelayService>();
        relay
            .Setup(service => service.GetStatus())
            .Returns(new TtsRelayStatus(false, true, false, false, false, false, null));
        var controller = new DiscordController(
            gateway.Object,
            relay.Object,
            NullLogger<DiscordController>.Instance
        );

        var result = controller.GetStatus();
        var payload = Assert.IsType<DiscordOperationResult<DiscordStatusResponse>>(
            Assert.IsType<OkObjectResult>(result.Result).Value
        );

        Assert.True(payload.Success);
        Assert.True(payload.Data!.IsConnected);
        Assert.Equal(DiscordGatewayConnectionState.Disconnected, payload.Data.State);
        Assert.Equal(0, payload.Data.ReconnectAttempts);
    }
}
