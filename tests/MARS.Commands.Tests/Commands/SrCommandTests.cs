using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.SoundRequest;
using Moq;

namespace MARS.Commands.Tests.Commands;

/// <summary>
/// Команда !sr передаёт в SoundRequest не только Twitch ID, но и отображаемое
/// имя заказчика, иначе пульт показывает только числовой идентификатор.
/// </summary>
public class SrCommandTests
{
    [Fact]
    public async Task Execute_ForwardsDisplayNameAndUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var api = new Mock<ISoundRequestApi>();
        api.Setup(instance =>
                instance.AddTrackAsync(
                    "track query",
                    "785975641",
                    It.IsAny<CancellationToken>(),
                    "Miku Enjoyer"
                )
            )
            .ReturnsAsync("Добавлено");

        var result = await new SrCommand(Client(api.Object).Object).ExecuteAsync(
            new Dictionary<string, object>
            {
                ["query"] = "track query",
                ["userId"] = "785975641",
                ["displayName"] = "Miku Enjoyer",
            },
            MARS.Commands.Application.Services.Entitys.Platform.Twitch,
            ct
        );

        Assert.True(result.Success);
        Assert.Equal("Добавлено", result.Text);
        api.Verify(
            instance =>
                instance.AddTrackAsync(
                    "track query",
                    "785975641",
                    It.IsAny<CancellationToken>(),
                    "Miku Enjoyer"
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Execute_FallsBackToUsernameWhenDisplayNameIsEmpty()
    {
        var ct = TestContext.Current.CancellationToken;
        var api = new Mock<ISoundRequestApi>();
        api.Setup(instance =>
                instance.AddTrackAsync(
                    "track query",
                    "42",
                    It.IsAny<CancellationToken>(),
                    "miku_login"
                )
            )
            .ReturnsAsync("ok");

        await new SrCommand(Client(api.Object).Object).ExecuteAsync(
            new Dictionary<string, object>
            {
                ["query"] = "track query",
                ["userId"] = "42",
                ["displayName"] = " ",
                ["username"] = "miku_login",
            },
            MARS.Commands.Application.Services.Entitys.Platform.Twitch,
            ct
        );

        api.Verify(
            instance =>
                instance.AddTrackAsync(
                    "track query",
                    "42",
                    It.IsAny<CancellationToken>(),
                    "miku_login"
                ),
            Times.Once
        );
    }

    private static Mock<IMarsGrpcClient> Client(ISoundRequestApi api)
    {
        var client = new Mock<IMarsGrpcClient>();
        client.SetupGet(instance => instance.SoundRequest).Returns(api);
        return client;
    }
}
