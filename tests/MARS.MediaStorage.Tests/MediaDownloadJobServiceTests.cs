using MARS.MediaStorage.Application.Downloads;
using MARS.MediaStorage.Infrastructure.Media.Downloads;
using MARS.Shared.Contracts.MediaStorage;
using Moq;

namespace MARS.MediaStorage.Tests;

public sealed class MediaDownloadJobServiceTests
{
    [Fact]
    public async Task RejectsSoundCloudPlaylistUrl()
    {
        var repository = new Mock<IMediaDownloadJobRepository>();
        var service = new MediaDownloadJobService(repository.Object);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(
                new CreateDownloadJobRequest
                {
                    Url = "https://soundcloud.com/forss/sets/example",
                    ActorId = "actor",
                },
                TestContext.Current.CancellationToken
            )
        );
        repository.Verify(
            repo =>
                repo.AddAsync(
                    It.IsAny<MARS.MediaStorage.Domain.Entities.MediaDownloadJob>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Theory]
    [InlineData("https://music.yandex.ru/playlists/25c5c17d-5f0b-681a-bce1-e6dc72b8891d")]
    [InlineData("https://music.yandex.ru/users/example/playlists/123")]
    [InlineData("https://music.yandex.ru/album/39688866")]
    [InlineData("https://music.yandex.ru/artist/12345")]
    public async Task RejectsYandexMusicNonTrackUrl(string url)
    {
        var repository = new Mock<IMediaDownloadJobRepository>();
        var service = new MediaDownloadJobService(repository.Object);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(
                new CreateDownloadJobRequest { Url = url, ActorId = "actor" },
                TestContext.Current.CancellationToken
            )
        );
        repository.Verify(
            repo =>
                repo.AddAsync(
                    It.IsAny<MARS.MediaStorage.Domain.Entities.MediaDownloadJob>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Theory]
    [InlineData("https://soundcloud.com/forss/flickermood", "soundcloud")]
    [InlineData("https://on.soundcloud.com/abc123", "soundcloud")]
    [InlineData("https://snd.sc/abc123", "soundcloud")]
    [InlineData("https://music.yandex.ru/album/39688866/track/143540328", "yandexmusic")]
    [InlineData("https://music.yandex.com/album/39688866/track/143540328", "yandexmusic")]
    [InlineData("https://music.yandex.kz/album/39688866/track/143540328", "yandexmusic")]
    [InlineData("https://music.yandex.by/album/39688866/track/143540328", "yandexmusic")]
    [InlineData("https://music.yandex.ua/album/39688866/track/143540328", "yandexmusic")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "youtube")]
    [InlineData("https://example.com/file.mp3", "direct")]
    public async Task ResolvesSourceKindByHost(string url, string expectedKind)
    {
        var repository = new Mock<IMediaDownloadJobRepository>();
        MARS.MediaStorage.Domain.Entities.MediaDownloadJob? created = null;
        repository
            .Setup(repo =>
                repo.AddAsync(
                    It.IsAny<MARS.MediaStorage.Domain.Entities.MediaDownloadJob>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<MARS.MediaStorage.Domain.Entities.MediaDownloadJob, CancellationToken>(
                (job, _) => created = job
            )
            .ReturnsAsync(
                (MARS.MediaStorage.Domain.Entities.MediaDownloadJob job, CancellationToken _) => job
            );
        var service = new MediaDownloadJobService(repository.Object);

        await service.CreateAsync(
            new CreateDownloadJobRequest { Url = url, ActorId = "actor" },
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(created);
        Assert.Equal(expectedKind, created!.SourceKind);
    }
}
