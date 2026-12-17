using Grpc.Core;
using MARS.Alerts.Api.Grpc;
using MARS.Shared.Contracts.Alerts;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using Proto = MARS.Shared.Contracts.Alerts.Control;

namespace MARS.Alerts.Tests.Services;

/// <summary>
/// Команда активации VipAlert рассылает событие оверлея с ником зрителя.
/// </summary>
public class VipAlertCommandTests
{
    [Fact]
    public async Task VipAlertCommand_BroadcastsOverlayEventWithDisplayName()
    {
        var overlay = new TestOverlayHub();
        overlay
            .ClientsMock.Setup(client => client.VipAlert(It.IsAny<VipAlertEvent>()))
            .Returns(Task.CompletedTask);
        var service = CreateService(overlay);

        var response = await service.InvokeCommand(
            new Proto.InvokeAlertCommandRequest
            {
                VipAlert = new Proto.VipAlertCommandPayload { DisplayName = " PyroKxnezxz " },
            },
            Context()
        );

        Assert.Contains("PyroKxnezxz", response.Result);
        overlay.ClientsMock.Verify(
            client => client.VipAlert(It.Is<VipAlertEvent>(e => e.DisplayName == "PyroKxnezxz")),
            Times.Once
        );
    }

    [Fact]
    public async Task VipAlertCommand_WithoutDisplayName_IsRejected()
    {
        var overlay = new TestOverlayHub();
        var service = CreateService(overlay);

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.InvokeCommand(
                new Proto.InvokeAlertCommandRequest
                {
                    VipAlert = new Proto.VipAlertCommandPayload { DisplayName = " " },
                },
                Context()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        overlay.ClientsMock.Verify(
            client => client.VipAlert(It.IsAny<VipAlertEvent>()),
            Times.Never
        );
    }

    private static AlertsControlGrpcService CreateService(TestOverlayHub overlay) =>
        new([], overlay.Context, NullLogger<AlertsControlGrpcService>.Instance);

    private static ServerCallContext Context()
    {
        var context = new Mock<ServerCallContext>();
        context
            .Protected()
            .SetupGet<CancellationToken>("CancellationTokenCore")
            .Returns(TestContext.Current.CancellationToken);
        return context.Object;
    }
}
