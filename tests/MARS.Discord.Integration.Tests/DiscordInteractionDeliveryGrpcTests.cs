using System.Text;
using MARS.Commands.Application.Services;
using MARS.Commands.Application.Services.Entitys;
using MARS.Discord.Integration.Tests.Fakes;
using MARS.Platform.Infrastructure.Grpc;
using Microsoft.Extensions.DependencyInjection;
using ProtoDiscord = MARS.Shared.Contracts.Discord.Control;

namespace MARS.Discord.Integration.Tests;

/// <summary>
/// gRPC-доставка ответа команды из MARS.Commands в interaction MARS.Discord на
/// настоящем loopback-хосте. Подменены только Discord API/токен (in-memory
/// interaction-сессия и gateway) и загрузка медиа-артефактов.
/// </summary>
public sealed class DiscordInteractionDeliveryGrpcTests
{
    [Fact]
    public async Task DeliverInteractionResponseDeliversTextAndAttachment()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await DiscordInteractionHostFixture.StartAsync(cancellationToken);
        var session = new FakeInteractionSession();
        var correlationId = host.Registry.Register(session);
        using var provider = host.CreateGrpcClientProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        var result = await client.Discord.DeliverInteractionResponseAsync(
            new ProtoDiscord.DiscordInteractionResponseRequest
            {
                CorrelationId = correlationId,
                Text = "ответ команды",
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
            cancellationToken
        );

        Assert.Equal(ProtoDiscord.DiscordInteractionDeliveryStatus.Delivered, result.Status);
        Assert.Equal(["ответ команды"], session.EditedTexts);
        var followup = Assert.Single(session.Followups);
        Assert.Equal("file.mp3", followup.FileName);
        Assert.Equal("подпись", followup.Caption);
        Assert.Equal(
            "artifact:https://example.test/file.mp3",
            Encoding.UTF8.GetString(followup.Content)
        );
        Assert.Empty(host.Gateway.SentMessages);
        Assert.Equal(19L * 1024 * 1024, Assert.Single(host.Downloader.Calls).MaxBytes);
    }

    [Fact]
    public async Task DeliverInteractionResponseReturnsNotFoundForMissingCorrelation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await DiscordInteractionHostFixture.StartAsync(cancellationToken);
        using var provider = host.CreateGrpcClientProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        var result = await client.Discord.DeliverInteractionResponseAsync(
            new ProtoDiscord.DiscordInteractionResponseRequest
            {
                CorrelationId = "missing-correlation",
                Text = "ответ",
            },
            cancellationToken
        );

        Assert.Equal(ProtoDiscord.DiscordInteractionDeliveryStatus.NotFound, result.Status);
        Assert.Empty(host.Gateway.SentMessages);
    }

    [Fact]
    public async Task DeliverInteractionResponseReturnsFailedWhenSessionRejectsEdit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await DiscordInteractionHostFixture.StartAsync(cancellationToken);
        var session = new FakeInteractionSession
        {
            EditFailure = new InvalidOperationException(
                "interaction expired: token interaction-secret-token"
            ),
        };
        var correlationId = host.Registry.Register(session);
        using var provider = host.CreateGrpcClientProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        var result = await client.Discord.DeliverInteractionResponseAsync(
            new ProtoDiscord.DiscordInteractionResponseRequest
            {
                CorrelationId = correlationId,
                Text = "ответ",
            },
            cancellationToken
        );

        Assert.Equal(ProtoDiscord.DiscordInteractionDeliveryStatus.Failed, result.Status);
        Assert.Empty(host.Gateway.SentMessages);
    }

    [Fact]
    public async Task CommandResponseDeliveryUsesInteractionThenFallsBackToChannel()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await DiscordInteractionHostFixture.StartAsync(cancellationToken);
        using var provider = host.CreateGrpcClientProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();
        var delivery = new CommandResponseDelivery(client);

        var deliveredSession = new FakeInteractionSession();
        var deliveredCorrelation = host.Registry.Register(deliveredSession);
        await delivery.SendAsync(
            Payload("успех") with
            {
                InteractionCorrelationId = deliveredCorrelation,
            },
            cancellationToken
        );

        Assert.Equal(["успех"], deliveredSession.EditedTexts);
        Assert.Empty(host.Gateway.SentMessages);

        var failedSession = new FakeInteractionSession
        {
            EditFailure = new InvalidOperationException(
                "interaction expired: token interaction-secret-token"
            ),
        };
        var failedCorrelation = host.Registry.Register(failedSession);

        await delivery.SendAsync(
            Payload("нет записи") with
            {
                InteractionCorrelationId = "missing-correlation",
            },
            cancellationToken
        );
        await delivery.SendAsync(
            Payload("ошибка") with
            {
                InteractionCorrelationId = failedCorrelation,
            },
            cancellationToken
        );

        Assert.Collection(
            host.Gateway.SentMessages,
            message =>
            {
                Assert.Equal(42UL, message.ChannelId);
                Assert.Equal("<@99> нет записи", message.Message);
                Assert.Equal(0UL, message.ReplyToMessageId);
            },
            message =>
            {
                Assert.Equal(42UL, message.ChannelId);
                Assert.Equal("<@99> ошибка", message.Message);
                Assert.Equal(0UL, message.ReplyToMessageId);
            }
        );
    }

    [Fact]
    public async Task CommandResponseDeliveryFallsBackToChannelFileOnFailedInteraction()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await DiscordInteractionHostFixture.StartAsync(cancellationToken);
        using var provider = host.CreateGrpcClientProvider();
        var client = provider.GetRequiredService<IMarsGrpcClient>();
        var delivery = new CommandResponseDelivery(client);
        var failedSession = new FakeInteractionSession
        {
            EditFailure = new InvalidOperationException("interaction expired"),
        };
        var correlationId = host.Registry.Register(failedSession);

        await delivery.SendAsync(
            Payload("ответ") with
            {
                InteractionCorrelationId = correlationId,
                Attachments =
                [
                    new CommandAttachment(
                        CommandAttachmentKind.File,
                        "https://example.test/file.txt",
                        "подпись",
                        "file.txt",
                        "text/plain"
                    ),
                ],
            },
            cancellationToken
        );

        var file = Assert.Single(host.Gateway.SentFiles);
        Assert.Equal(42UL, file.ChannelId);
        Assert.Equal("file.txt", file.FileName);
        Assert.Equal("<@99> подпись", file.Caption);
        Assert.Equal(0UL, file.ReplyToMessageId);
        Assert.Single(host.Downloader.Calls);
    }

    private static CommandResponsePayload Payload(string text) =>
        new("Discord", "42", null, text)
        {
            CallerId = "99",
            CallerUserName = "user",
            CallerDisplayName = "User",
        };
}
