using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.TelegramAdmin;
using MARS.Twitch.Infrastructure.Services.VoiceClips;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Client.Interfaces;
using TwitchLib.Client.Models;

namespace MARS.Twitch.Tests.Services;

public class VoiceClipNotificationSenderTests
{
    [Fact]
    public async Task SendToTwitchChatSendsMessageWhenConnected()
    {
        var client = ConnectedTwitchClient();

        var result = await Create(client.Object, Mock.Of<IMarsGrpcClient>())
            .SendToTwitchChatAsync("Привет чат", TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal("Сообщение отправлено в чат канала.", result.Message);
        client.Verify(
            instance =>
                instance.SendMessageAsync(
                    It.IsAny<JoinedChannel>(),
                    "Привет чат",
                    It.IsAny<bool>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task SendToTwitchChatReportsDisconnectedChatWithoutThrowing()
    {
        var client = new Mock<ITwitchClient>();
        client.SetupGet(instance => instance.IsConnected).Returns(false);

        var result = await Create(client.Object, Mock.Of<IMarsGrpcClient>())
            .SendToTwitchChatAsync("Привет чат", TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("не подключён", result.Message);
        client.Verify(
            instance =>
                instance.SendMessageAsync(
                    It.IsAny<JoinedChannel>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task SendToTwitchChatCatchesSendErrors()
    {
        var client = ConnectedTwitchClient();
        client
            .Setup(instance =>
                instance.SendMessageAsync(
                    It.IsAny<JoinedChannel>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("irc error"));

        var result = await Create(client.Object, Mock.Of<IMarsGrpcClient>())
            .SendToTwitchChatAsync("Привет чат", TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal("Не удалось отправить сообщение в чат канала.", result.Message);
    }

    [Fact]
    public async Task SendToTelegramUsesAdminGrpcAndReportsRecipients()
    {
        AdminMessageRequest? captured = null;
        var (grpc, admin) = CreateGrpc(recipients: 3);
        admin
            .Setup(instance =>
                instance.SendToAdminsAsync(
                    It.IsAny<AdminMessageRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (AdminMessageRequest request, CancellationToken _) =>
                {
                    captured = request;
                    return new AdminMessageReply { Recipients = 3 };
                }
            );

        var result = await Create(Mock.Of<ITwitchClient>(), grpc.Object)
            .SendToTelegramAsync("<b>Клип</b>", TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal("Отправлено администраторам: 3", result.Message);
        Assert.NotNull(captured);
        Assert.Equal("MARS.TwitchCore", captured.Service);
        Assert.Equal("<b>Клип</b>", captured.Message);
    }

    [Fact]
    public async Task SendToTelegramReportsFailureWhenNoRecipients()
    {
        var (grpc, admin) = CreateGrpc(recipients: 0);

        var result = await Create(Mock.Of<ITwitchClient>(), grpc.Object)
            .SendToTelegramAsync("<b>Клип</b>", TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal("Сообщение не доставлено администраторам.", result.Message);
        admin.Verify(
            instance =>
                instance.SendToAdminsAsync(
                    It.IsAny<AdminMessageRequest>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task SendToTelegramCatchesRpcErrorWithoutLeakingDetails()
    {
        var (grpc, admin) = CreateGrpc();
        admin
            .Setup(instance =>
                instance.SendToAdminsAsync(
                    It.IsAny<AdminMessageRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(
                new RpcException(new Status(StatusCode.FailedPrecondition, "bot token secret-123"))
            );
        var logger = new CapturingLogger();

        var result = await new VoiceClipNotificationSender(
            Mock.Of<ITwitchClient>(),
            grpc.Object,
            logger
        ).SendToTelegramAsync("<b>Клип</b>", TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal("Не удалось отправить сообщение администраторам.", result.Message);
        Assert.DoesNotContain("secret-123", result.Message);
        Assert.Single(logger.Entries);
        Assert.All(logger.Entries, entry => Assert.Null(entry.Exception));
        Assert.Contains("FailedPrecondition", logger.Entries[0].Message);
        Assert.DoesNotContain(
            "secret-123",
            string.Join(" ", logger.Entries.Select(entry => entry.Message))
        );
    }

    [Fact]
    public async Task SendToTelegramCatchesUnexpectedErrorsWithoutLeakingDetails()
    {
        var (grpc, admin) = CreateGrpc();
        admin
            .Setup(instance =>
                instance.SendToAdminsAsync(
                    It.IsAny<AdminMessageRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("secret-token-456"));

        var result = await Create(Mock.Of<ITwitchClient>(), grpc.Object)
            .SendToTelegramAsync("<b>Клип</b>", TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal("Не удалось отправить сообщение администраторам.", result.Message);
        Assert.DoesNotContain("secret-token-456", result.Message);
    }

    private static VoiceClipNotificationSender Create(ITwitchClient client, IMarsGrpcClient grpc) =>
        new(client, grpc, NullLogger<VoiceClipNotificationSender>.Instance);

    private static Mock<ITwitchClient> ConnectedTwitchClient()
    {
        var channel = new JoinedChannel(TwitchConstants.Channel);
        var client = new Mock<ITwitchClient>();
        client.SetupGet(instance => instance.IsConnected).Returns(true);
        client.SetupGet(instance => instance.JoinedChannels).Returns([channel]);
        client.Setup(instance => instance.GetJoinedChannel(It.IsAny<string>())).Returns(channel);
        client
            .Setup(instance =>
                instance.SendMessageAsync(
                    It.IsAny<JoinedChannel>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>()
                )
            )
            .Returns(Task.CompletedTask);
        return client;
    }

    private sealed class CapturingLogger : ILogger<VoiceClipNotificationSender>
    {
        public List<(string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            Entries.Add((formatter(state, exception), exception));
        }
    }

    private static (Mock<IMarsGrpcClient> Grpc, Mock<ITelegramAdminApi> Admin) CreateGrpc(
        int recipients = 1
    )
    {
        var admin = new Mock<ITelegramAdminApi>();
        admin
            .Setup(instance =>
                instance.SendToAdminsAsync(
                    It.IsAny<AdminMessageRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new AdminMessageReply { Recipients = recipients });
        var telegram = new Mock<ITelegramApi>();
        telegram.SetupGet(instance => instance.Admin).Returns(admin.Object);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(instance => instance.Telegram).Returns(telegram.Object);
        return (grpc, admin);
    }
}
