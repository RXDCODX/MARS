using Grpc.Core;
using MARS.Alerts.Infrastructure.Alerts;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Tests.Services;

/// <summary>
/// Профиль стримера читается только из базы MARS.Twitch: gRPC-метод
/// <c>GetStoredUserByLogin</c> не должен ходить в Twitch Helix и создавать
/// пользователя при промахе.
/// </summary>
public class TwitchStreamerProfileSourceTests
{
    private readonly Mock<IMarsGrpcClient> _grpc = new();
    private readonly Mock<ITwitchApi> _twitch = new();

    public TwitchStreamerProfileSourceTests()
    {
        _grpc.SetupGet(client => client.Twitch).Returns(_twitch.Object);
    }

    [Fact]
    public async Task UsesStoredUserLookup()
    {
        var profile = new TwitchUserDto
        {
            TwitchId = TwitchConstants.ChannelId,
            UserLogin = TwitchConstants.Channel,
            DisplayName = "RX",
            ChatColor = "#123456",
        };
        _twitch
            .Setup(client =>
                client.GetStoredUserByLoginAsync(
                    TwitchConstants.Channel,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(profile);

        var result = await Create().GetStreamerAsync(TestContext.Current.CancellationToken);

        Assert.Same(profile, result);
        _twitch.Verify(
            client =>
                client.EnsureUserByLoginAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task MissingStoredUserReturnsNull()
    {
        _twitch
            .Setup(client =>
                client.GetStoredUserByLoginAsync(
                    TwitchConstants.Channel,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((TwitchUserDto?)null);

        var result = await Create().GetStreamerAsync(TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    [Fact]
    public async Task RpcFailureReturnsNull()
    {
        _twitch
            .Setup(client =>
                client.GetStoredUserByLoginAsync(
                    TwitchConstants.Channel,
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.NotFound, "нет пользователя")));

        var result = await Create().GetStreamerAsync(TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    private TwitchStreamerProfileSource Create() =>
        new(_grpc.Object, NullLogger<TwitchStreamerProfileSource>.Instance);
}
