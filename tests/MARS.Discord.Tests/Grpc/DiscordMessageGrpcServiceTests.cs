using Grpc.Core;
using MARS.Discord.Api.Grpc;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using DeliveryStatus = MARS.Discord.Application.Models.DiscordInteractionDeliveryStatus;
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

    [Fact]
    public async Task DeliverInteractionResponseMapsRequestAndResult()
    {
        var delivery = new Mock<IDiscordInteractionDelivery>();
        delivery
            .Setup(item =>
                item.DeliverAsync(
                    "corr-1",
                    "ответ",
                    It.Is<IReadOnlyList<DiscordInteractionDeliveryAttachment>>(list =>
                        list.Count == 1
                        && list[0].Url == "https://example.test/file.mp3"
                        && list[0].FileName == "file.mp3"
                        && list[0].MimeType == "audio/mpeg"
                        && list[0].Caption == "подпись"
                        && list[0].MediaKind == 2
                    ),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(DeliveryStatus.Delivered);

        var result = await Create(new Mock<IDiscordGatewayService>(), delivery)
            .DeliverInteractionResponse(
                new ProtoDiscord.DiscordInteractionResponseRequest
                {
                    CorrelationId = "corr-1",
                    Text = "ответ",
                    Attachments =
                    {
                        new ProtoDiscord.DiscordInteractionAttachment
                        {
                            Url = "https://example.test/file.mp3",
                            FileName = "file.mp3",
                            MimeType = "audio/mpeg",
                            Caption = "подпись",
                            MediaKind = 2,
                        },
                    },
                },
                Mock.Of<ServerCallContext>()
            );

        Assert.Equal(ProtoDiscord.DiscordInteractionDeliveryStatus.Delivered, result.Status);
    }

    [Fact]
    public async Task DeliverInteractionResponseMapsNotFoundAndFailure()
    {
        var delivery = new Mock<IDiscordInteractionDelivery>();
        delivery
            .SetupSequence(item =>
                item.DeliverAsync(
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<IReadOnlyList<DiscordInteractionDeliveryAttachment>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(DeliveryStatus.NotFound)
            .ReturnsAsync(DeliveryStatus.Failed);
        var service = Create(new Mock<IDiscordGatewayService>(), delivery);
        var request = new ProtoDiscord.DiscordInteractionResponseRequest
        {
            CorrelationId = "corr",
            Text = "ответ",
        };

        var notFound = await service.DeliverInteractionResponse(
            request,
            Mock.Of<ServerCallContext>()
        );
        var failed = await service.DeliverInteractionResponse(
            request,
            Mock.Of<ServerCallContext>()
        );

        Assert.Equal(ProtoDiscord.DiscordInteractionDeliveryStatus.NotFound, notFound.Status);
        Assert.Equal(ProtoDiscord.DiscordInteractionDeliveryStatus.Failed, failed.Status);
    }

    [Fact]
    public async Task DeliverInteractionResponseRejectsEmptyCorrelation()
    {
        var service = Create(
            new Mock<IDiscordGatewayService>(),
            new Mock<IDiscordInteractionDelivery>()
        );

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.DeliverInteractionResponse(
                new ProtoDiscord.DiscordInteractionResponseRequest { Text = "ответ" },
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }

    private static DiscordMessageGrpcService Create(Mock<IDiscordGatewayService> gateway)
    {
        return Create(gateway, new Mock<IDiscordInteractionDelivery>());
    }

    private static DiscordMessageGrpcService Create(
        Mock<IDiscordGatewayService> gateway,
        Mock<IDiscordInteractionDelivery> delivery
    )
    {
        return new DiscordMessageGrpcService(
            gateway.Object,
            Mock.Of<IMediaArtifactDownloader>(),
            delivery.Object,
            NullLogger<DiscordMessageGrpcService>.Instance
        );
    }
}
