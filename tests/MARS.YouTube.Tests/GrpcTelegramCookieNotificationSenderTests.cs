using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.YouTube.Infrastructure.YtDlp.Cookies;
using Moq;

namespace MARS.YouTube.Tests;

public class GrpcTelegramCookieNotificationSenderTests
{
    [Fact]
    public async Task SendsToEveryConfiguredChat()
    {
        var messages = new Mock<ITelegramMessagesApi>();
        messages
            .Setup(item =>
                item.SendAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(true);
        var telegram = new Mock<ITelegramApi>();
        telegram.SetupGet(item => item.Messages).Returns(messages.Object);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(item => item.Telegram).Returns(telegram.Object);
        var sender = new GrpcTelegramCookieNotificationSender(grpc.Object);

        var delivered = await sender.SendAsync(
            [10, 20],
            "text",
            TestContext.Current.CancellationToken
        );

        Assert.True(delivered);
        messages.Verify(
            item => item.SendAsync(10, "text", It.IsAny<CancellationToken>()),
            Times.Once
        );
        messages.Verify(
            item => item.SendAsync(20, "text", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task ReturnsFalseWhenAnyChatFailsOrListIsEmpty()
    {
        var messages = new Mock<ITelegramMessagesApi>();
        messages
            .Setup(item => item.SendAsync(10, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        messages
            .Setup(item => item.SendAsync(20, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var telegram = new Mock<ITelegramApi>();
        telegram.SetupGet(item => item.Messages).Returns(messages.Object);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(item => item.Telegram).Returns(telegram.Object);
        var sender = new GrpcTelegramCookieNotificationSender(grpc.Object);

        Assert.False(
            await sender.SendAsync([10, 20], "text", TestContext.Current.CancellationToken)
        );
        Assert.False(await sender.SendAsync([], "text", TestContext.Current.CancellationToken));
    }
}
