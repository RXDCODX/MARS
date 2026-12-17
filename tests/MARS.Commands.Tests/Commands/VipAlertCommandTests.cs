using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Alerts;
using Moq;
using Proto = MARS.Shared.Contracts.Alerts.Control;

namespace MARS.Commands.Tests.Commands;

/// <summary>
/// Команда vipalert передаёт ник зрителя в MARS.Alerts и различает отказ
/// аргументов и недоступность сервиса.
/// </summary>
public class VipAlertCommandTests
{
    [Fact]
    public async Task Execute_PassesDisplayNameToAlerts()
    {
        var alerts = new Mock<IAlertsApi>();
        alerts
            .Setup(api =>
                api.InvokeCommandAsync(
                    It.Is<Proto.InvokeAlertCommandRequest>(request =>
                        request.VipAlert.DisplayName == "Pyro"
                    ),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Proto.InvokeAlertCommandResponse { Result = "ok" });
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.Alerts).Returns(alerts.Object);

        var result = await new VipAlertCommand(grpc.Object).ExecuteAsync(
            new Dictionary<string, object> { ["displayName"] = " Pyro " },
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.Equal("ok", result.Text);
    }

    [Fact]
    public async Task Execute_WithoutDisplayName_Fails()
    {
        var result = await new VipAlertCommand(new Mock<IMarsGrpcClient>().Object).ExecuteAsync(
            new Dictionary<string, object>(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.BadArguments, result.ErrorCode);
    }

    [Fact]
    public async Task Execute_WhenAlertsUnavailable_ReturnsFailure()
    {
        var alerts = new Mock<IAlertsApi>();
        alerts
            .Setup(api =>
                api.InvokeCommandAsync(
                    It.IsAny<Proto.InvokeAlertCommandRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "нет связи")));
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.Alerts).Returns(alerts.Object);

        var result = await new VipAlertCommand(grpc.Object).ExecuteAsync(
            new Dictionary<string, object> { ["displayName"] = "Pyro" },
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.TargetUnreachable, result.ErrorCode);
    }
}
