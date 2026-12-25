using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Interaction;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Discord.Tests.Services.Interaction;

public sealed class DiscordInteractionDeliveryTests
{
    private static readonly CancellationToken CancellationToken = TestContext
        .Current
        .CancellationToken;

    [Fact]
    public async Task TextEditsOriginalInteractionResponse()
    {
        var session = new Mock<IDiscordInteractionSession>();
        var (delivery, registry) = Create(session);
        var correlationId = registry.Register(session.Object);

        var status = await delivery.DeliverAsync(
            correlationId,
            "ответ команды",
            Array.Empty<DiscordInteractionDeliveryAttachment>(),
            CancellationToken
        );

        Assert.Equal(DiscordInteractionDeliveryStatus.Delivered, status);
        session.Verify(
            instance => instance.EditOriginalResponseAsync("ответ команды", CancellationToken),
            Times.Once
        );
        session.Verify(
            instance =>
                instance.CreateFollowupFileAsync(
                    It.IsAny<Stream>(),
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task MultipleAttachmentsAreFollowupsAndMissingTextGetsFallback()
    {
        var session = new Mock<IDiscordInteractionSession>();
        var downloader = new Mock<IMediaArtifactDownloader>();
        downloader
            .Setup(download =>
                download.DownloadAsync(
                    It.IsAny<string>(),
                    It.IsAny<long>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(() => new MemoryStream([1, 2, 3]));
        var (delivery, registry) = Create(session, downloader: downloader);
        var correlationId = registry.Register(session.Object);
        var attachments = new[]
        {
            new DiscordInteractionDeliveryAttachment(
                "https://example.test/one",
                "one.bin",
                "application/octet-stream",
                "первый",
                3
            ),
            new DiscordInteractionDeliveryAttachment(
                "https://example.test/two",
                "two.bin",
                "application/octet-stream",
                string.Empty,
                3
            ),
        };
        string? editedText = null;
        session
            .Setup(instance =>
                instance.EditOriginalResponseAsync(
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<string, CancellationToken>((text, _) => editedText = text)
            .Returns(Task.CompletedTask);

        var status = await delivery.DeliverAsync(
            correlationId,
            "   ",
            attachments,
            CancellationToken
        );

        Assert.Equal(DiscordInteractionDeliveryStatus.Delivered, status);
        Assert.False(string.IsNullOrWhiteSpace(editedText));
        session.Verify(
            instance =>
                instance.CreateFollowupFileAsync(
                    It.IsAny<Stream>(),
                    "one.bin",
                    "первый",
                    CancellationToken
                ),
            Times.Once
        );
        session.Verify(
            instance =>
                instance.CreateFollowupFileAsync(
                    It.IsAny<Stream>(),
                    "two.bin",
                    null,
                    CancellationToken
                ),
            Times.Once
        );
        downloader.Verify(
            download =>
                download.DownloadAsync(
                    "https://example.test/one",
                    19L * 1024 * 1024,
                    CancellationToken
                ),
            Times.Once
        );
        downloader.Verify(
            download =>
                download.DownloadAsync(
                    "https://example.test/two",
                    19L * 1024 * 1024,
                    CancellationToken
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task MissingOrExpiredCorrelationReturnsNotFound()
    {
        var session = new Mock<IDiscordInteractionSession>();
        var time = new ManualTimerTimeProvider();
        var (delivery, registry) = Create(session, time: time);
        var correlationId = registry.Register(session.Object);
        time.UtcNow = time.UtcNow.AddMinutes(16);

        var expired = await delivery.DeliverAsync(
            correlationId,
            "ответ",
            Array.Empty<DiscordInteractionDeliveryAttachment>(),
            CancellationToken
        );
        var missing = await delivery.DeliverAsync(
            "unknown",
            "ответ",
            Array.Empty<DiscordInteractionDeliveryAttachment>(),
            CancellationToken
        );

        Assert.Equal(DiscordInteractionDeliveryStatus.NotFound, expired);
        Assert.Equal(DiscordInteractionDeliveryStatus.NotFound, missing);
        session.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EditFailureReturnsFailed()
    {
        var session = new Mock<IDiscordInteractionSession>();
        session
            .Setup(instance =>
                instance.EditOriginalResponseAsync(
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("interaction expired"));
        var (delivery, registry) = Create(session);
        var correlationId = registry.Register(session.Object);

        var status = await delivery.DeliverAsync(
            correlationId,
            "ответ",
            Array.Empty<DiscordInteractionDeliveryAttachment>(),
            CancellationToken
        );

        Assert.Equal(DiscordInteractionDeliveryStatus.Failed, status);
    }

    [Fact]
    public async Task DownloadFailureReturnsFailedAndKeepsOriginalNotThinking()
    {
        var session = new Mock<IDiscordInteractionSession>();
        var downloader = new Mock<IMediaArtifactDownloader>();
        downloader
            .Setup(download =>
                download.DownloadAsync(
                    It.IsAny<string>(),
                    It.IsAny<long>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("artifact unavailable"));
        var (delivery, registry) = Create(session, downloader: downloader);
        var correlationId = registry.Register(session.Object);

        var status = await delivery.DeliverAsync(
            correlationId,
            string.Empty,
            [
                new DiscordInteractionDeliveryAttachment(
                    "https://example.test/big",
                    "big.bin",
                    "application/octet-stream",
                    string.Empty,
                    3
                ),
            ],
            CancellationToken
        );

        Assert.Equal(DiscordInteractionDeliveryStatus.Failed, status);
        session.Verify(
            instance =>
                instance.EditOriginalResponseAsync(
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        session.Verify(
            instance =>
                instance.CreateFollowupFileAsync(
                    It.IsAny<Stream>(),
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task FollowupFailureReturnsFailed()
    {
        var session = new Mock<IDiscordInteractionSession>();
        session
            .Setup(instance =>
                instance.CreateFollowupFileAsync(
                    It.IsAny<Stream>(),
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("followup failed"));
        var downloader = new Mock<IMediaArtifactDownloader>();
        downloader
            .Setup(download =>
                download.DownloadAsync(
                    It.IsAny<string>(),
                    It.IsAny<long>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(() => new MemoryStream([1]));
        var (delivery, registry) = Create(session, downloader: downloader);
        var correlationId = registry.Register(session.Object);

        var status = await delivery.DeliverAsync(
            correlationId,
            "ответ",
            [
                new DiscordInteractionDeliveryAttachment(
                    "https://example.test/file",
                    "file.bin",
                    "application/octet-stream",
                    string.Empty,
                    3
                ),
            ],
            CancellationToken
        );

        Assert.Equal(DiscordInteractionDeliveryStatus.Failed, status);
    }

    private static (
        MARS.Discord.Api.Services.DiscordInteractionDelivery Delivery,
        DiscordInteractionRegistry Registry
    ) Create(
        Mock<IDiscordInteractionSession> session,
        Mock<IMediaArtifactDownloader>? downloader = null,
        ManualTimerTimeProvider? time = null
    )
    {
        var registry = new DiscordInteractionRegistry(time ?? new ManualTimerTimeProvider());
        var delivery = new MARS.Discord.Api.Services.DiscordInteractionDelivery(
            registry,
            downloader?.Object ?? Mock.Of<IMediaArtifactDownloader>(),
            NullLogger<MARS.Discord.Api.Services.DiscordInteractionDelivery>.Instance
        );

        return (delivery, registry);
    }
}
