using System.Text.Json;
using Grpc.Core;
using MARS.Commands.Application.Services;
using MARS.Commands.Application.Services.Entitys;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Discord;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Shared.Contracts.Twitch.Control;
using Moq;
using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;

namespace MARS.Commands.Tests.Services;

public sealed class CommandResponseDeliveryTests
{
    [Fact]
    public async Task TwitchReplyUsesSourceMessage()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var twitch = new Mock<ITwitchApi>();
        grpc.SetupGet(client => client.Twitch).Returns(twitch.Object);
        twitch
            .Setup(client =>
                client.SendChatMessageAsync(
                    It.IsAny<TwitchChatSendRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(true);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Twitch", "channel", "message-id", "ответ", "123", "login"),
            TestContext.Current.CancellationToken
        );

        twitch.Verify(
            client =>
                client.SendChatMessageAsync(
                    It.Is<TwitchChatSendRequest>(request =>
                        request.Channel == "channel"
                        && request.Message == "ответ"
                        && request.ReplyTo == "message-id"
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task TwitchReplyFailureFallsBackToMention()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var twitch = new Mock<ITwitchApi>();
        grpc.SetupGet(client => client.Twitch).Returns(twitch.Object);
        twitch
            .SetupSequence(client =>
                client.SendChatMessageAsync(
                    It.IsAny<TwitchChatSendRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Internal, "reply failed")))
            .ReturnsAsync(true);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Twitch", "channel", "message-id", "ответ", "123", "login"),
            TestContext.Current.CancellationToken
        );

        twitch.Verify(
            client =>
                client.SendChatMessageAsync(
                    It.Is<TwitchChatSendRequest>(request =>
                        request.ReplyTo == string.Empty && request.Message == "@login ответ"
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DiscordReplyUsesReplyOverload()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var discord = new Mock<IDiscordApi>();
        grpc.SetupGet(client => client.Discord).Returns(discord.Object);
        discord
            .Setup(client =>
                client.SendMessageAsync("42", "ответ", 777L, It.IsAny<CancellationToken>())
            )
            .Returns(Task.CompletedTask);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Discord", "42", "777", "ответ", "99", "user"),
            TestContext.Current.CancellationToken
        );

        discord.Verify(
            client => client.SendMessageAsync("42", "ответ", 777L, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DiscordWithoutSourceMessageMentionsUser()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var discord = new Mock<IDiscordApi>();
        grpc.SetupGet(client => client.Discord).Returns(discord.Object);
        discord
            .Setup(client =>
                client.SendMessageAsync("42", It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Returns(Task.CompletedTask);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Discord", "42", null, "ответ", "99", "user"),
            TestContext.Current.CancellationToken
        );

        discord.Verify(
            client => client.SendMessageAsync("42", "<@99> ответ", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DiscordReplyFailureFallsBackToMention()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var discord = new Mock<IDiscordApi>();
        grpc.SetupGet(client => client.Discord).Returns(discord.Object);
        discord
            .Setup(client =>
                client.SendMessageAsync("42", "ответ", 777L, It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Internal, "reply failed")));
        discord
            .Setup(client =>
                client.SendMessageAsync("42", It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Returns(Task.CompletedTask);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Discord", "42", "777", "ответ", "99", "user"),
            TestContext.Current.CancellationToken
        );

        discord.Verify(
            client => client.SendMessageAsync("42", "<@99> ответ", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task TelegramAttachmentWithoutSourceMessageMentionsInCaption()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var messages = new Mock<ITelegramMessagesApi>();
        var telegram = new Mock<ITelegramApi>();
        grpc.SetupGet(client => client.Telegram).Returns(telegram.Object);
        telegram.SetupGet(api => api.Messages).Returns(messages.Object);
        messages
            .Setup(client =>
                client.SendMediaAsync(
                    -100,
                    "https://example.test/file",
                    "file.txt",
                    "text/plain",
                    It.IsAny<string>(),
                    0,
                    3,
                    0,
                    0,
                    0,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(true);
        var payload = Payload("Telegram", "-100", null, string.Empty, "99", "user") with
        {
            Attachments =
            [
                new CommandAttachment(
                    CommandAttachmentKind.File,
                    "https://example.test/file",
                    "подпись",
                    "file.txt",
                    "text/plain"
                ),
            ],
        };

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            payload,
            TestContext.Current.CancellationToken
        );

        messages.Verify(
            client =>
                client.SendMediaAsync(
                    -100,
                    "https://example.test/file",
                    "file.txt",
                    "text/plain",
                    "<a href=\"tg://user?id=99\">user</a> подпись",
                    0,
                    3,
                    0,
                    0,
                    0,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task TelegramReplyUsesReplyOverload()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var messages = new Mock<ITelegramMessagesApi>();
        var telegram = new Mock<ITelegramApi>();
        grpc.SetupGet(client => client.Telegram).Returns(telegram.Object);
        telegram.SetupGet(api => api.Messages).Returns(messages.Object);
        messages
            .Setup(client => client.SendAsync(-100, "ответ", 55L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Telegram", "-100", "55", "ответ", "99", "user"),
            TestContext.Current.CancellationToken
        );

        messages.Verify(
            client => client.SendAsync(-100, "ответ", 55L, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task TelegramWithoutSourceMessageMentionsUserWithHtmlLink()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var messages = new Mock<ITelegramMessagesApi>();
        var telegram = new Mock<ITelegramApi>();
        grpc.SetupGet(client => client.Telegram).Returns(telegram.Object);
        telegram.SetupGet(api => api.Messages).Returns(messages.Object);
        messages
            .Setup(client =>
                client.SendAsync(-100, It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(true);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Telegram", "-100", null, "ответ", "99", "user", "Имя <A>"),
            TestContext.Current.CancellationToken
        );

        messages.Verify(
            client =>
                client.SendAsync(
                    -100,
                    "<a href=\"tg://user?id=99\">Имя &lt;A&gt;</a> ответ",
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task ApiDoesNotSendAnything()
    {
        var grpc = new Mock<IMarsGrpcClient>(MockBehavior.Strict);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Api", null, null, "ответ", "99", "user"),
            TestContext.Current.CancellationToken
        );

        grpc.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task DiscordInteractionDeliveryIsUsedForSlashResponse()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var discord = new Mock<IDiscordApi>();
        grpc.SetupGet(client => client.Discord).Returns(discord.Object);
        discord
            .Setup(client =>
                client.DeliverInteractionResponseAsync(
                    It.Is<ProtoDiscord.DiscordInteractionResponseRequest>(request =>
                        request.CorrelationId == "corr-1"
                        && request.Text == "ответ"
                        && request.Attachments.Count == 1
                        && request.Attachments[0].Url == "https://example.test/file"
                        && request.Attachments[0].FileName == "file.txt"
                        && request.Attachments[0].MimeType == "text/plain"
                        && request.Attachments[0].Caption == "подпись"
                        && request.Attachments[0].MediaKind == 3
                    ),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProtoDiscord.DiscordInteractionResponseResult
                {
                    Status = ProtoDiscord.DiscordInteractionDeliveryStatus.Delivered,
                }
            );

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            InteractionPayload(),
            TestContext.Current.CancellationToken
        );

        discord.Verify(
            client =>
                client.SendMessageAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        discord.Verify(
            client =>
                client.SendFileAsync(
                    It.IsAny<ProtoDiscord.DiscordFileSendRequest>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task DiscordInteractionNotFoundFallsBackToChannelWithoutMentionInInteraction()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var discord = new Mock<IDiscordApi>();
        grpc.SetupGet(client => client.Discord).Returns(discord.Object);
        discord
            .Setup(client =>
                client.DeliverInteractionResponseAsync(
                    It.IsAny<ProtoDiscord.DiscordInteractionResponseRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProtoDiscord.DiscordInteractionResponseResult
                {
                    Status = ProtoDiscord.DiscordInteractionDeliveryStatus.NotFound,
                }
            );
        discord
            .Setup(client =>
                client.SendMessageAsync("42", It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Returns(Task.CompletedTask);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Discord", "42", null, "ответ", "99", "user") with
            {
                InteractionCorrelationId = "corr-expired",
            },
            TestContext.Current.CancellationToken
        );

        discord.Verify(
            client => client.SendMessageAsync("42", "<@99> ответ", It.IsAny<CancellationToken>()),
            Times.Once
        );
        discord.Verify(
            client =>
                client.DeliverInteractionResponseAsync(
                    It.Is<ProtoDiscord.DiscordInteractionResponseRequest>(request =>
                        request.CorrelationId == "corr-expired"
                        && request.Text == "ответ"
                        && !request.Text.Contains("<@99>", StringComparison.Ordinal)
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DiscordInteractionRpcFailureFallsBackToChannel()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var discord = new Mock<IDiscordApi>();
        grpc.SetupGet(client => client.Discord).Returns(discord.Object);
        discord
            .Setup(client =>
                client.DeliverInteractionResponseAsync(
                    It.IsAny<ProtoDiscord.DiscordInteractionResponseRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "discord down")));
        discord
            .Setup(client =>
                client.SendMessageAsync("42", It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Returns(Task.CompletedTask);

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            Payload("Discord", "42", null, "ответ", "99", "user") with
            {
                InteractionCorrelationId = "corr-1",
            },
            TestContext.Current.CancellationToken
        );

        discord.Verify(
            client => client.SendMessageAsync("42", "<@99> ответ", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DiscordInteractionFailureFallsBackToChannelFiles()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var discord = new Mock<IDiscordApi>();
        grpc.SetupGet(client => client.Discord).Returns(discord.Object);
        discord
            .Setup(client =>
                client.DeliverInteractionResponseAsync(
                    It.IsAny<ProtoDiscord.DiscordInteractionResponseRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProtoDiscord.DiscordInteractionResponseResult
                {
                    Status = ProtoDiscord.DiscordInteractionDeliveryStatus.Failed,
                }
            );
        discord
            .Setup(client =>
                client.SendFileAsync(
                    It.IsAny<ProtoDiscord.DiscordFileSendRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        var payload = Payload("Discord", "42", null, "ответ", "99", "user") with
        {
            InteractionCorrelationId = "corr-1",
            Attachments =
            [
                new CommandAttachment(
                    CommandAttachmentKind.File,
                    "https://example.test/file",
                    "подпись",
                    "file.txt",
                    "text/plain"
                ),
            ],
        };

        await new CommandResponseDelivery(grpc.Object).SendAsync(
            payload,
            TestContext.Current.CancellationToken
        );

        discord.Verify(
            client =>
                client.SendFileAsync(
                    It.Is<ProtoDiscord.DiscordFileSendRequest>(request =>
                        request.ChannelId == "42"
                        && request.FileUrl == "https://example.test/file"
                        && request.Caption == "<@99> подпись"
                        && request.ReplyToMessageId == 0
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public void OldPayloadWithoutCallerFieldsDeserializes()
    {
        var payload = JsonSerializer.Deserialize<CommandResponsePayload>(
            "{\"Platform\":\"Twitch\",\"ReplyTo\":\"channel\",\"SourceMessageId\":\"1\",\"Text\":\"ответ\",\"Attachments\":null}"
        );

        Assert.NotNull(payload);
        Assert.Null(payload.CallerId);
        Assert.Null(payload.CallerUserName);
        Assert.Null(payload.CallerDisplayName);
        Assert.Null(payload.InteractionCorrelationId);
    }

    [Fact]
    public void CorrelationSurvivesPayloadSerialization()
    {
        var payload = Payload("Discord", "42", null, "ответ", "99", "user") with
        {
            InteractionCorrelationId = "corr-1",
        };

        var restored = JsonSerializer.Deserialize<CommandResponsePayload>(
            JsonSerializer.Serialize(payload)
        );

        Assert.NotNull(restored);
        Assert.Equal("corr-1", restored.InteractionCorrelationId);
    }

    private static CommandResponsePayload InteractionPayload()
    {
        return Payload("Discord", "42", null, "ответ", "99", "user") with
        {
            InteractionCorrelationId = "corr-1",
            Attachments =
            [
                new CommandAttachment(
                    CommandAttachmentKind.File,
                    "https://example.test/file",
                    "подпись",
                    "file.txt",
                    "text/plain"
                ),
            ],
        };
    }

    private static CommandResponsePayload Payload(
        string platform,
        string? replyTo,
        string? sourceMessageId,
        string text,
        string callerId,
        string? userName,
        string? displayName = null
    )
    {
        return new CommandResponsePayload(platform, replyTo, sourceMessageId, text)
        {
            CallerId = callerId,
            CallerUserName = userName,
            CallerDisplayName = displayName,
        };
    }
}
