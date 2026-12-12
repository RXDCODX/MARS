using Grpc.Core;
using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.MediaStorage;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel;
using MARS.Twitch.Infrastructure.Services.HelloVideos;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wolverine;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Нотификатор приветственного видео.
///
/// Видео уходит отдельным событием с уже подставленными пользователем и медиа.
/// Проверяется, что без медиа событие не публикуется: иначе OBS получил бы
/// оповещение без файла и показал бы пустую плашку.
/// </summary>
public class HelloVideoNotifierTests
{
    [Fact]
    public async Task AlertIsPublishedWithMedia()
    {
        var media = Media();
        var bus = new Mock<IMessageBus>();
        var mediaStorage = new Mock<IMediaStorageApi>();
        mediaStorage
            .Setup(client =>
                client.GetMediaInfoAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(media);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.MediaStorage).Returns(mediaStorage.Object);
        var attemptId = Guid.NewGuid();

        var sent = await new HelloVideoNotifier(
            bus.Object,
            grpc.Object,
            NullLogger<HelloVideoNotifier>.Instance
        ).SendAlertAsync(Alert(media.Id, attemptId: attemptId));

        Assert.True(sent);
        bus.Verify(
            publisher =>
                publisher.PublishAsync(
                    It.Is<HelloVideoAlertRequestedEvent>(request =>
                        request.Media == media && request.AttemptId == attemptId
                    ),
                    It.IsAny<DeliveryOptions>()
                ),
            Times.Once
        );
    }

    /// <summary>
    /// В событии подставляется автор приветствия: OBS подписывает оповещение его
    /// именем.
    /// </summary>
    [Fact]
    public async Task AuthorIsAttachedToTheEvent()
    {
        var media = Media();
        var bus = new Mock<IMessageBus>();
        var mediaStorage = new Mock<IMediaStorageApi>();
        mediaStorage
            .Setup(client =>
                client.GetMediaInfoAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(media);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.MediaStorage).Returns(mediaStorage.Object);
        var alert = Alert(media.Id, "Pyro", "#FF0000");

        await new HelloVideoNotifier(
            bus.Object,
            grpc.Object,
            NullLogger<HelloVideoNotifier>.Instance
        ).SendAlertAsync(alert);

        bus.Verify(
            publisher =>
                publisher.PublishAsync(
                    It.Is<HelloVideoAlertRequestedEvent>(request =>
                        request.DisplayName == "Pyro"
                        && request.User != null
                        && request.User.DisplayName == "Pyro"
                        && request.User.ChatColor == "#FF0000"
                    ),
                    It.IsAny<DeliveryOptions>()
                ),
            Times.Once
        );
    }

    /// <summary>
    /// Без идентификатора медиа событие не уходит: файла нет, показывать нечего.
    /// </summary>
    [Fact]
    public async Task AlertWithoutMediaIdIsSkipped()
    {
        var bus = new Mock<IMessageBus>();

        var sent = await new HelloVideoNotifier(
            bus.Object,
            new Mock<IMarsGrpcClient>().Object,
            NullLogger<HelloVideoNotifier>.Instance
        ).SendAlertAsync(Alert(Guid.Empty));

        Assert.False(sent);
        Assert.Empty(bus.Invocations);
    }

    /// <summary>
    /// Без идентификатора попытки нельзя сопоставить подтверждение со строкой
    /// зрителя, поэтому событие не публикуется.
    /// </summary>
    [Fact]
    public async Task AlertWithoutAttemptIdIsSkipped()
    {
        var media = Media();
        var bus = new Mock<IMessageBus>();
        var mediaStorage = new Mock<IMediaStorageApi>();
        mediaStorage
            .Setup(client =>
                client.GetMediaInfoAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(media);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.MediaStorage).Returns(mediaStorage.Object);

        var sent = await new HelloVideoNotifier(
            bus.Object,
            grpc.Object,
            NullLogger<HelloVideoNotifier>.Instance
        ).SendAlertAsync(Alert(media.Id, attemptId: Guid.Empty));

        Assert.False(sent);
        Assert.Empty(bus.Invocations);
    }

    /// <summary>
    /// Медиа, которого нет в хранилище, не публикуется: событие без файла показало бы
    /// зрителю пустую плашку.
    /// </summary>
    [Fact]
    public async Task MissingMediaIsSkipped()
    {
        var bus = new Mock<IMessageBus>();

        var missingMediaStorage = new Mock<IMediaStorageApi>();
        missingMediaStorage
            .Setup(client =>
                client.GetMediaInfoAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((MediaInfo?)null);
        var missingGrpc = new Mock<IMarsGrpcClient>();
        missingGrpc.SetupGet(client => client.MediaStorage).Returns(missingMediaStorage.Object);

        var sent = await new HelloVideoNotifier(
            bus.Object,
            missingGrpc.Object,
            NullLogger<HelloVideoNotifier>.Instance
        ).SendAlertAsync(Alert(Guid.CreateVersion7()));

        Assert.False(sent);
        Assert.Empty(bus.Invocations);
    }

    private static HelloVideoAlertDto Alert(
        Guid mediaInfoId,
        string displayName = "Pyro",
        string? chatColor = null,
        Guid? attemptId = null
    ) =>
        new()
        {
            AttemptId = attemptId ?? Guid.NewGuid(),
            TwitchId = "pyro-id",
            MediaInfoId = mediaInfoId,
            DisplayName = displayName,
            ChatColor = chatColor,
            Message = "привет",
        };

    private static MediaInfo Media() =>
        new()
        {
            TextInfo = new MediaTextInfo { Text = "привет" },
            FileInfo = new MediaFileInfo
            {
                Type = MediaType.Video,
                FilePath = "/Alerts/hello.mp4",
                FileName = "hello.mp4",
                Extension = ".mp4",
            },
            PositionInfo = new MediaPositionInfo(),
            MetaInfo = new MediaMetaInfo { DisplayName = "привет" },
            StylesInfo = new MediaStylesInfo(),
        };
}
