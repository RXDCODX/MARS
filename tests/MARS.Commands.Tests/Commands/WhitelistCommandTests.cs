using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using Moq;

namespace MARS.Commands.Tests.Commands;

/// <summary>
/// Команда <c>/whitelist</c> показывает и ручную выдачу, и текущих участников
/// донатного чата с пометкой источника.
/// </summary>
public sealed class WhitelistCommandTests
{
    [Fact]
    public async Task ListsBothSources()
    {
        var command = new WhitelistCommand(
            Grpc(
                new TelegramWhitelistEntry("manual-user", "manual"),
                new TelegramWhitelistEntry("chat-user", "chat")
            )
        );

        var result = await command.ExecuteAsync(
            new Dictionary<string, object>(),
            cancellationToken: Token
        );

        Assert.True(result.Success);
        Assert.Contains("manual-user — вручную", result.Text);
        Assert.Contains("chat-user — донатный чат", result.Text);
    }

    [Fact]
    public async Task EmptyListIsReported()
    {
        var command = new WhitelistCommand(Grpc());

        var result = await command.ExecuteAsync(
            new Dictionary<string, object>(),
            cancellationToken: Token
        );

        Assert.True(result.Success);
        Assert.Contains("пуст", result.Text);
    }

    private static IMarsGrpcClient Grpc(params TelegramWhitelistEntry[] entries)
    {
        var messages = new Mock<ITelegramMessagesApi>();
        messages
            .Setup(api => api.GetWhitelistAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);

        var telegram = new Mock<ITelegramApi>();
        telegram.SetupGet(api => api.Messages).Returns(messages.Object);

        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.Telegram).Returns(telegram.Object);
        return grpc.Object;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
}
