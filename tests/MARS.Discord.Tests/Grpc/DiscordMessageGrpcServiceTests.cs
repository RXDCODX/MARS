using Grpc.Core;
using MARS.Discord.Api.Grpc;
using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;

namespace MARS.Discord.Tests.Grpc;

public sealed class DiscordMessageGrpcServiceTests
{
    [Fact]
    public async Task SendMessageWithReplyIdUsesReply()
    {
        var gateway = new Mock<IDiscordGatewayService>();
        gateway
            .Setup(item => item.SendReplyAsync(100, "ответ", 55, It.IsAny<CancellationToken>()))
            .ReturnsAsync(DiscordOperationResult.Ok());

        await Create(gateway)
            .SendMessage(
                new ProtoDiscord.DiscordMessageSendRequest
                {
                    ChannelId = "100",
                    Message = "ответ",
                    ReplyToMessageId = 55,
                },
                Mock.Of<ServerCallContext>()
            );

        gateway.Verify(
            item => item.SendReplyAsync(100, "ответ", 55, It.IsAny<CancellationToken>()),
            Times.Once
        );
        gateway.Verify(
            item => item.SendMessageAsync(100, "ответ", It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task SendMessageWithoutReplyIdUsesPlainSend()
    {
        var gateway = new Mock<IDiscordGatewayService>();
        gateway
            .Setup(item => item.SendMessageAsync(100, "ответ", It.IsAny<CancellationToken>()))
            .ReturnsAsync(DiscordOperationResult.Ok());

        await Create(gateway)
            .SendMessage(
                new ProtoDiscord.DiscordMessageSendRequest { ChannelId = "100", Message = "ответ" },
                Mock.Of<ServerCallContext>()
            );

        gateway.Verify(
            item => item.SendMessageAsync(100, "ответ", It.IsAny<CancellationToken>()),
            Times.Once
        );
        gateway.Verify(
            item =>
                item.SendReplyAsync(
                    It.IsAny<ulong>(),
                    It.IsAny<string>(),
                    It.IsAny<ulong>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    private static DiscordMessageGrpcService Create(Mock<IDiscordGatewayService> gateway)
    {
        return new DiscordMessageGrpcService(
            gateway.Object,
            Mock.Of<IMediaArtifactDownloader>(),
            NullLogger<DiscordMessageGrpcService>.Instance
        );
    }
}
