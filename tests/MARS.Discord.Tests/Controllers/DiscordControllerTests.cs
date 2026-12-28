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
            new Mock<IDiscordHealthProbeService>().Object,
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
            new Mock<IDiscordHealthProbeService>().Object,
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
        Assert.Equal(DiscordHealthProbeState.Disabled, payload.Data.HealthCheckState);
    }

    [Fact]
    public void StatusExposesHealthProbeFieldsWithStringChannelId()
    {
        var gateway = new Mock<IDiscordGatewayStatus>();
        gateway.Setup(service => service.GetGatewayStatus()).Returns(ConnectedSnapshot());
        var relay = new Mock<IDiscordTtsVoiceRelayService>();
        relay
            .Setup(service => service.GetStatus())
            .Returns(new TtsRelayStatus(false, true, false, false, false, false, null));
        var probe = new Mock<IDiscordHealthProbeService>();
        probe.Setup(service => service.GetStatus()).Returns(ProbeStatus());
        var controller = Create(gateway.Object, relay.Object, probe.Object);

        var result = controller.GetStatus();
        var payload = Assert.IsType<DiscordOperationResult<DiscordStatusResponse>>(
            Assert.IsType<OkObjectResult>(result.Result).Value
        );

        var data = payload.Data!;
        Assert.True(data.HealthCheckConfigured);
        Assert.Equal("1234567890123456789", data.HealthCheckChannelId);
        Assert.Equal(DiscordHealthProbeState.Succeeded, data.HealthCheckState);
        Assert.Equal(41, data.HealthCheckLastLatencyMs);
        Assert.Equal(2, data.HealthCheckConsecutiveFailures);
        Assert.Equal("last error", data.HealthCheckLastError);
        Assert.NotNull(data.HealthCheckLastRunAtUtc);
        Assert.NotNull(data.HealthCheckLastSuccessAtUtc);
        Assert.NotNull(data.HealthCheckNextRunAtUtc);
    }

    [Fact]
    public async Task SaveHealthCheckChannelAcceptsStringNumberAndNull()
    {
        var ct = TestContext.Current.CancellationToken;
        var probe = new Mock<IDiscordHealthProbeService>();
        probe
            .Setup(service =>
                service.SetChannelAsync(It.IsAny<ulong?>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(DiscordOperationResult.Ok());
        probe.Setup(service => service.GetStatus()).Returns(ProbeStatus());
        var controller = Create(
            new Mock<IDiscordGatewayStatus>().Object,
            new Mock<IDiscordTtsVoiceRelayService>().Object,
            probe.Object
        );

        var stringResult = await controller.SaveHealthCheckChannel(
            new DiscordHealthCheckChannelRequest { ChannelId = Json(""""1234567890123456789"""") },
            ct
        );
        var numberResult = await controller.SaveHealthCheckChannel(
            new DiscordHealthCheckChannelRequest { ChannelId = Json("42") },
            ct
        );
        var clearResult = await controller.SaveHealthCheckChannel(
            new DiscordHealthCheckChannelRequest { ChannelId = Json("null") },
            ct
        );

        Assert.True(Payload<DiscordHealthCheckStatusDto>(stringResult).Success);
        Assert.True(Payload<DiscordHealthCheckStatusDto>(numberResult).Success);
        Assert.True(Payload<DiscordHealthCheckStatusDto>(clearResult).Success);
        Assert.Equal(
            "1234567890123456789",
            Payload<DiscordHealthCheckStatusDto>(stringResult).Data?.ChannelId
        );
        probe.Verify(service => service.SetChannelAsync(1234567890123456789UL, ct), Times.Once);
        probe.Verify(service => service.SetChannelAsync(42UL, ct), Times.Once);
        probe.Verify(service => service.SetChannelAsync(null, ct), Times.Once);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"abc\"")]
    [InlineData("\"0\"")]
    [InlineData("0")]
    [InlineData("{}")]
    public async Task SaveHealthCheckChannelRejectsInvalidPayload(string json)
    {
        var probe = new Mock<IDiscordHealthProbeService>();
        probe.Setup(service => service.GetStatus()).Returns(ProbeStatus());
        probe
            .Setup(service =>
                service.SetChannelAsync(It.IsAny<ulong?>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(DiscordOperationResult.Ok());
        var controller = Create(
            new Mock<IDiscordGatewayStatus>().Object,
            new Mock<IDiscordTtsVoiceRelayService>().Object,
            probe.Object
        );

        var result = await controller.SaveHealthCheckChannel(
            new DiscordHealthCheckChannelRequest { ChannelId = Json(json) },
            TestContext.Current.CancellationToken
        );

        if (json == "null")
        {
            // null — штатная очистка канала, а не ошибка.
            Assert.True(Payload<DiscordHealthCheckStatusDto>(result).Success);
            return;
        }

        Assert.False(Payload<DiscordHealthCheckStatusDto>(result).Success);
        probe.Verify(
            service => service.SetChannelAsync(It.IsAny<ulong?>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task SaveHealthCheckChannelHandlesNullBodyAndPersistenceFailure()
    {
        var probe = new Mock<IDiscordHealthProbeService>();
        probe.Setup(service => service.GetStatus()).Returns(ProbeStatus());
        probe
            .Setup(service =>
                service.SetChannelAsync(It.IsAny<ulong?>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(DiscordOperationResult.Bad("settings down"));
        var controller = Create(
            new Mock<IDiscordGatewayStatus>().Object,
            new Mock<IDiscordTtsVoiceRelayService>().Object,
            probe.Object
        );

        var nullBody = await controller.SaveHealthCheckChannel(
            null,
            TestContext.Current.CancellationToken
        );
        var failure = await controller.SaveHealthCheckChannel(
            new DiscordHealthCheckChannelRequest { ChannelId = Json("42") },
            TestContext.Current.CancellationToken
        );

        Assert.False(Payload<DiscordHealthCheckStatusDto>(nullBody).Success);
        var failedPayload = Payload<DiscordHealthCheckStatusDto>(failure);
        Assert.False(failedPayload.Success);
        Assert.Equal("settings down", failedPayload.Message);
    }

    [Fact]
    public async Task RunHealthCheckReturnsLatencyAndStatus()
    {
        var probe = new Mock<IDiscordHealthProbeService>();
        probe
            .Setup(service => service.RunManualAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DiscordHealthProbeResult(true, 37, null, ProbeStatus()));
        var controller = Create(
            new Mock<IDiscordGatewayStatus>().Object,
            new Mock<IDiscordTtsVoiceRelayService>().Object,
            probe.Object
        );

        var result = await controller.RunHealthCheck(TestContext.Current.CancellationToken);

        var payload = Payload<DiscordHealthCheckRunResponse>(result);
        Assert.True(payload.Success);
        Assert.True(payload.Data!.Success);
        Assert.Equal(37, payload.Data.LatencyMs);
        Assert.Equal(DiscordHealthProbeState.Succeeded, payload.Data.Status.State);
    }

    [Fact]
    public async Task RunHealthCheckReportsFailureAndExceptionSafely()
    {
        var probe = new Mock<IDiscordHealthProbeService>();
        probe
            .SetupSequence(service => service.RunManualAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DiscordHealthProbeResult(false, null, "probe failed", ProbeStatus()))
            .ThrowsAsync(new InvalidOperationException("boom secret"));
        probe.Setup(service => service.GetStatus()).Returns(ProbeStatus());
        var controller = Create(
            new Mock<IDiscordGatewayStatus>().Object,
            new Mock<IDiscordTtsVoiceRelayService>().Object,
            probe.Object
        );

        var failure = await controller.RunHealthCheck(TestContext.Current.CancellationToken);
        var exception = await controller.RunHealthCheck(TestContext.Current.CancellationToken);

        Assert.False(Payload<DiscordHealthCheckRunResponse>(failure).Success);
        Assert.Equal("probe failed", Payload<DiscordHealthCheckRunResponse>(failure).Data?.Error);
        Assert.False(Payload<DiscordHealthCheckRunResponse>(exception).Success);
    }

    [Fact]
    public async Task ReconnectReturnsUpdatedStatusOnSuccessAndFailure()
    {
        var snapshot = ConnectedSnapshot() with { State = DiscordGatewayConnectionState.Connected };
        var gateway = new Mock<IDiscordGatewayStatus>();
        gateway.Setup(service => service.GetGatewayStatus()).Returns(snapshot);
        gateway
            .SetupSequence(service =>
                service.ReconnectWithRebuildAsync(It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new DiscordReconnectResult(true, null, snapshot))
            .ReturnsAsync(
                new DiscordReconnectResult(
                    false,
                    "timeout",
                    snapshot with
                    {
                        State = DiscordGatewayConnectionState.Reconnecting,
                    }
                )
            );
        var relay = new Mock<IDiscordTtsVoiceRelayService>();
        relay
            .Setup(service => service.GetStatus())
            .Returns(new TtsRelayStatus(false, true, false, false, false, false, null));
        var probe = new Mock<IDiscordHealthProbeService>();
        probe.Setup(service => service.GetStatus()).Returns(ProbeStatus());
        var controller = Create(gateway.Object, relay.Object, probe.Object);

        var success = await controller.Reconnect(TestContext.Current.CancellationToken);
        var failure = await controller.Reconnect(TestContext.Current.CancellationToken);

        var successPayload = Payload<DiscordStatusResponse>(success);
        Assert.True(successPayload.Success);
        Assert.Equal(DiscordGatewayConnectionState.Connected, successPayload.Data!.State);
        var failurePayload = Payload<DiscordStatusResponse>(failure);
        Assert.False(failurePayload.Success);
        Assert.Equal("timeout", failurePayload.Message);
        Assert.Equal(DiscordGatewayConnectionState.Reconnecting, failurePayload.Data!.State);
    }

    [Fact]
    public async Task ReconnectExceptionIsReportedAsBadResult()
    {
        var gateway = new Mock<IDiscordGatewayStatus>();
        gateway
            .Setup(service => service.ReconnectWithRebuildAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        var probe = new Mock<IDiscordHealthProbeService>();
        probe.Setup(service => service.GetStatus()).Returns(ProbeStatus());
        var controller = Create(
            gateway.Object,
            new Mock<IDiscordTtsVoiceRelayService>().Object,
            probe.Object
        );

        var result = await controller.Reconnect(TestContext.Current.CancellationToken);

        Assert.False(Payload<DiscordStatusResponse>(result).Success);
    }

    [Fact]
    public void MutatingEndpointsRequireServiceApiKeyPolicy()
    {
        var methods = new[]
        {
            nameof(DiscordController.SaveHealthCheckChannel),
            nameof(DiscordController.RunHealthCheck),
            nameof(DiscordController.Reconnect),
        };

        foreach (var methodName in methods)
        {
            var method = typeof(DiscordController).GetMethod(methodName)!;
            var attribute = Assert.Single(
                method
                    .GetCustomAttributes(
                        typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),
                        false
                    )
                    .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()
            );
            Assert.Equal("ServiceApiKey", attribute.Policy);
        }
    }

    private static DiscordOperationResult<T> Payload<T>(
        ActionResult<DiscordOperationResult<T>> result
    )
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        return Assert.IsType<DiscordOperationResult<T>>(ok.Value);
    }

    private static DiscordController Create(
        IDiscordGatewayStatus gateway,
        IDiscordTtsVoiceRelayService relay,
        IDiscordHealthProbeService probe
    ) => new(gateway, relay, probe, NullLogger<DiscordController>.Instance);

    private static System.Text.Json.JsonElement? Json(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static DiscordGatewayStatusSnapshot ConnectedSnapshot() =>
        new(
            DiscordGatewayConnectionState.Connected,
            true,
            new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero),
            null,
            null,
            null,
            new DateTimeOffset(2026, 12, 28, 10, 1, 0, TimeSpan.Zero),
            30,
            0,
            null
        );

    private static DiscordHealthProbeStatusSnapshot ProbeStatus() =>
        new(
            true,
            1234567890123456789,
            DiscordHealthProbeState.Succeeded,
            new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 28, 10, 0, 1, TimeSpan.Zero),
            41,
            new DateTimeOffset(2026, 12, 28, 10, 10, 0, TimeSpan.Zero),
            2,
            "last error"
        );
}
