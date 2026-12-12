using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using Moq;

namespace MARS.Commands.Tests.Commands;

/// <summary>
/// Диагностическая команда hello-video: передаёт имя и цвет в MARS.Twitch и
/// отличает «сервис недоступен» от «видео не сгенерировано».
/// </summary>
public class HellovideoCommandTests
{
    [Fact]
    public async Task Execute_ReturnsVideoTextOnSuccess()
    {
        var ct = TestContext.Current.CancellationToken;
        var twitch = Twitch(status: StatusCode.OK, text: "Pyro");

        var result = await new HellovideoCommand(Client(twitch.Object).Object).ExecuteAsync(
            new Dictionary<string, object> { ["name"] = "Pyro" },
            cancellationToken: ct
        );

        Assert.True(result.Success);
        Assert.Equal("Pyro", result.Text);
        twitch.Verify(
            api => api.TestHelloVideoAsync("Pyro", "white", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Execute_PassesCustomColor()
    {
        var ct = TestContext.Current.CancellationToken;
        var twitch = Twitch(status: StatusCode.OK, text: "Pyro");

        await new HellovideoCommand(Client(twitch.Object).Object).ExecuteAsync(
            new Dictionary<string, object> { ["name"] = "Pyro", ["color"] = "#FF0000" },
            cancellationToken: ct
        );

        twitch.Verify(
            api => api.TestHelloVideoAsync("Pyro", "#FF0000", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Execute_FailsWhenNameIsMissing()
    {
        var ct = TestContext.Current.CancellationToken;
        var command = new HellovideoCommand(new Mock<IMarsGrpcClient>().Object);

        var result = await command.ExecuteAsync(
            new Dictionary<string, object>(),
            cancellationToken: ct
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.BadArguments, result.ErrorCode);
    }

    [Fact]
    public async Task Execute_FailsWhenVideoIsNotGenerated()
    {
        var ct = TestContext.Current.CancellationToken;
        var twitch = Twitch(status: StatusCode.OK, text: string.Empty);

        var result = await new HellovideoCommand(Client(twitch.Object).Object).ExecuteAsync(
            new Dictionary<string, object> { ["name"] = "Pyro" },
            cancellationToken: ct
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.TargetUnreachable, result.ErrorCode);
    }

    [Fact]
    public async Task Execute_FailsWhenServiceIsUnreachable()
    {
        var ct = TestContext.Current.CancellationToken;
        var twitch = new Mock<ITwitchApi>();
        twitch
            .Setup(api =>
                api.TestHelloVideoAsync(
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "нет связи")));

        var result = await new HellovideoCommand(Client(twitch.Object).Object).ExecuteAsync(
            new Dictionary<string, object> { ["name"] = "Pyro" },
            cancellationToken: ct
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.TargetUnreachable, result.ErrorCode);
    }

    private static Mock<ITwitchApi> Twitch(StatusCode status, string text)
    {
        var twitch = new Mock<ITwitchApi>();
        twitch
            .Setup(api =>
                api.TestHelloVideoAsync(
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(text);

        return twitch;
    }

    private static Mock<IMarsGrpcClient> Client(ITwitchApi twitch)
    {
        var client = new Mock<IMarsGrpcClient>();
        client.SetupGet(grpc => grpc.Twitch).Returns(twitch);

        return client;
    }
}
