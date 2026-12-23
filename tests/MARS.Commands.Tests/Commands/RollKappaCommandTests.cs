using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Alerts;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Twitch.Models;
using Moq;
using Proto = MARS.Shared.Contracts.Alerts.Control;

namespace MARS.Commands.Tests.Commands;

/// <summary>
/// Команда rollkappa передаёт пользователя в MARS.Alerts для Эмодзи-рулетки
/// и различает отказ аргументов и недоступность сервиса.
/// </summary>
public class RollKappaCommandTests
{
    [Fact]
    public async Task Execute_SendsUserPayloadToAlerts()
    {
        var twitch = new Mock<ITwitchApi>();
        twitch
            .Setup(api => api.EnsureUserByLoginAsync("viewer", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new TwitchUserDto
                {
                    TwitchId = "123",
                    UserLogin = "viewer",
                    DisplayName = "Viewer",
                    ChatColor = "#FF0000",
                }
            );
        var alerts = new Mock<IAlertsApi>();
        alerts
            .Setup(api =>
                api.InvokeCommandAsync(
                    It.Is<Proto.InvokeAlertCommandRequest>(request =>
                        request.EmojiRoulette.TwitchId == "123"
                        && request.EmojiRoulette.Login == "viewer"
                        && request.EmojiRoulette.Color == "#FF0000"
                    ),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Proto.InvokeAlertCommandResponse { Result = "🎰 выпало 777" });
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.Twitch).Returns(twitch.Object);
        grpc.SetupGet(client => client.Alerts).Returns(alerts.Object);

        var result = await new RollKappaCommand(grpc.Object).ExecuteAsync(
            new Dictionary<string, object> { ["targetLogin"] = " @viewer " },
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.Equal("🎰 выпало 777", result.Text);
    }

    [Fact]
    public async Task Execute_WithoutTargetLogin_Fails()
    {
        var result = await new RollKappaCommand(new Mock<IMarsGrpcClient>().Object).ExecuteAsync(
            new Dictionary<string, object>(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.BadArguments, result.ErrorCode);
    }

    [Fact]
    public async Task Execute_WhenAlertsUnavailable_ReturnsFailure()
    {
        var twitch = new Mock<ITwitchApi>();
        twitch
            .Setup(api =>
                api.EnsureUserByLoginAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new TwitchUserDto
                {
                    TwitchId = "123",
                    UserLogin = "viewer",
                    DisplayName = "Viewer",
                }
            );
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
        grpc.SetupGet(client => client.Twitch).Returns(twitch.Object);
        grpc.SetupGet(client => client.Alerts).Returns(alerts.Object);

        var result = await new RollKappaCommand(grpc.Object).ExecuteAsync(
            new Dictionary<string, object> { ["targetLogin"] = "viewer" },
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.TargetUnreachable, result.ErrorCode);
    }

    [Fact]
    public async Task Execute_WhenTwitchUserMissing_Fails()
    {
        var twitch = new Mock<ITwitchApi>();
        twitch
            .Setup(api =>
                api.EnsureUserByLoginAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((TwitchUserDto?)null);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.Twitch).Returns(twitch.Object);

        var result = await new RollKappaCommand(grpc.Object).ExecuteAsync(
            new Dictionary<string, object> { ["targetLogin"] = "viewer" },
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.BadArguments, result.ErrorCode);
    }
}
