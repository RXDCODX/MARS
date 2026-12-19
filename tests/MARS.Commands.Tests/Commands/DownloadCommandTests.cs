using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.MediaStorage;
using MARS.Shared.Contracts.MediaStorage;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using CommandPlatform = MARS.Commands.Application.Services.Entitys.Platform;

namespace MARS.Commands.Tests.Commands;

public sealed class DownloadCommandTests
{
    [Fact]
    public void DescribesYandexMusicSupport()
    {
        var command = CreateCommand(out _);

        Assert.Contains("Яндекс.Музыка", command.Description, StringComparison.Ordinal);
        Assert.Contains(
            "Яндекс.Музыки",
            Assert.Single(command.Parameters).Description,
            StringComparison.Ordinal
        );
    }

    [Theory]
    [InlineData("yandexmusic", 0, "Загрузка аудио")]
    [InlineData("soundcloud", 0, "Загрузка аудио")]
    [InlineData("youtube", 2, "Загрузка аудио")]
    [InlineData("youtube", 1, "Видео начинает обрабатываться")]
    public async Task AckReflectsAudioAndVideoSources(
        string sourceKind,
        int artifactKind,
        string expectedText
    )
    {
        var command = CreateCommand(out _, sourceKind, artifactKind);

        var result = await command.ExecuteAsync(
            new Dictionary<string, object>
            {
                ["url"] = "https://music.yandex.ru/album/39688866/track/143540328",
                ["userId"] = "user",
            },
            CommandPlatform.Telegram,
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success, result.Text);
        Assert.Equal(CommandErrorCode.Accepted, result.ErrorCode);
        Assert.Contains(expectedText, result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MapsInvalidArgumentToBadArguments()
    {
        var command = CreateCommand(out var mediaStorage, sourceKind: "yandexmusic");
        mediaStorage
            .Setup(client =>
                client.CreateDownloadJobAsync(
                    It.IsAny<CreateDownloadJobRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(
                new RpcException(new Status(StatusCode.InvalidArgument, "плейлист не поддержан"))
            );

        var result = await command.ExecuteAsync(
            new Dictionary<string, object>
            {
                ["url"] = "https://music.yandex.ru/playlists/123",
                ["userId"] = "user",
            },
            CommandPlatform.Telegram,
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.BadArguments, result.ErrorCode);
        Assert.Contains("плейлист не поддержан", result.Text, StringComparison.Ordinal);
    }

    private static DownloadCommand CreateCommand(out Mock<IMediaStorageApi> mediaStorage)
    {
        return CreateCommand(out mediaStorage, "yandexmusic", 0);
    }

    private static DownloadCommand CreateCommand(
        out Mock<IMediaStorageApi> mediaStorage,
        string sourceKind,
        int artifactKind = 0
    )
    {
        mediaStorage = new Mock<IMediaStorageApi>();
        mediaStorage
            .Setup(client =>
                client.CreateDownloadJobAsync(
                    It.IsAny<CreateDownloadJobRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new DownloadJobResponse
                {
                    JobId = "12345678-1234-1234-1234-123456789abc",
                    Title = "VIBE COP",
                    SourceKind = sourceKind,
                    ArtifactKind = artifactKind,
                }
            );
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.MediaStorage).Returns(mediaStorage.Object);
        var businessActivity = new Mock<IBusinessActivityLogger>();
        return new DownloadCommand(
            grpc.Object,
            businessActivity.Object,
            NullLogger<DownloadCommand>.Instance
        );
    }
}
