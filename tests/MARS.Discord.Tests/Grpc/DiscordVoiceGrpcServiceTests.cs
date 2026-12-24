using Grpc.Core;
using MARS.Discord.Api.Grpc;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;

namespace MARS.Discord.Tests.Grpc;

/// <summary>
/// Проверка голосового присутствия строится на кэше gateway, поэтому сеть
/// Discord в тесте не нужна. Главное решение — канал чужой гильдии не
/// подтверждает вход: состояние ищется по всем гильдиям бота, а ответ должен
/// относиться только к запрошенной.
/// </summary>
public class DiscordVoiceGrpcServiceTests
{
    private const ulong GuildId = 10;
    private const ulong OtherGuildId = 20;
    private const ulong ChannelId = 100;
    private const ulong UserId = 1000;

    [Fact]
    public async Task UserInGuildVoiceChannelIsReported()
    {
        var service = Create(CreateGateway(ChannelId, GuildId));

        var response = await service.IsUserInVoice(Request("10", "1000"), Context());

        Assert.True(response.InVoice);
        Assert.Equal("100", response.ChannelId);
    }

    /// <summary>
    /// Пользователь сидит в голосовом канале другой гильдии — для запрошенной
    /// он не в голосе.
    /// </summary>
    [Fact]
    public async Task VoiceChannelOfAnotherGuildIsNotReported()
    {
        var service = Create(CreateGateway(ChannelId, OtherGuildId));

        var response = await service.IsUserInVoice(Request("10", "1000"), Context());

        Assert.False(response.InVoice);
        Assert.Empty(response.ChannelId);
    }

    [Fact]
    public async Task UserOutOfVoiceIsNotReported()
    {
        var service = Create(CreateGateway(null, null));

        var response = await service.IsUserInVoice(Request("10", "1000"), Context());

        Assert.False(response.InVoice);
        Assert.Empty(response.ChannelId);
    }

    [Theory]
    [InlineData("", "1000")]
    [InlineData("10", "")]
    [InlineData("guild", "1000")]
    [InlineData("10", "user")]
    [InlineData("0", "1000")]
    [InlineData("10", "0")]
    public async Task InvalidIdentifiersAreRejected(string guildId, string userId)
    {
        var service = Create(CreateGateway(ChannelId, GuildId));

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.IsUserInVoice(Request(guildId, userId), Context())
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }

    [Fact]
    public async Task DisconnectedClientIsUnavailable()
    {
        var service = Create(CreateGateway(ChannelId, GuildId), connected: false);

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.IsUserInVoice(Request("10", "1000"), Context())
        );

        Assert.Equal(StatusCode.Unavailable, exception.StatusCode);
    }

    private static ProtoDiscord.DiscordUserVoiceRequest Request(string guildId, string userId) =>
        new() { GuildId = guildId, UserId = userId };

    private static ServerCallContext Context() => Mock.Of<ServerCallContext>();

    private static DiscordMessageGrpcService Create(
        Mock<IDiscordGatewayService> gateway,
        bool connected = true
    )
    {
        gateway.SetupGet(g => g.IsConnected).Returns(connected);

        return new DiscordMessageGrpcService(
            gateway.Object,
            Mock.Of<IMediaArtifactDownloader>(),
            Mock.Of<IDiscordInteractionDelivery>(),
            NullLogger<DiscordMessageGrpcService>.Instance
        );
    }

    private static Mock<IDiscordGatewayService> CreateGateway(
        ulong? userChannelId,
        ulong? channelGuildId
    )
    {
        var gateway = new Mock<IDiscordGatewayService>();
        gateway.Setup(g => g.GetUserVoiceChannelId(UserId)).Returns(userChannelId);
        gateway.Setup(g => g.GetGuildIdWithChannel(ChannelId)).Returns(channelGuildId);

        return gateway;
    }
}
