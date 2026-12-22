using MARS.MediaStorage.Application.Git;
using MARS.MediaStorage.Infrastructure.Git;
using Microsoft.Extensions.Logging;
using Moq;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Автофиксация изменений, появившихся в обход API хранилища. Тесты фиксируют
/// два требования: служебные каталоги (<c>_trash</c>, dot-сегменты) не уходят
/// во внешний репозиторий, а ошибки git не роняют фоновую сверку.
/// </summary>
public class MediaGitAutoCommitterTests
{
    private readonly Mock<IMediaGitService> _git = new(MockBehavior.Strict);
    private readonly Mock<IMediaGitStatusCache> _statusCache = new(MockBehavior.Strict);
    private readonly Mock<ILogger<MediaGitAutoCommitter>> _logger = new();

    public MediaGitAutoCommitterTests()
    {
        _statusCache.SetupGet(cache => cache.IsRefreshing).Returns(false);
    }

    private MediaGitAutoCommitter Create() => new(_git.Object, _statusCache.Object, _logger.Object);

    private static GitStatusResult Status(params string[] pendingPaths) =>
        new(
            IsRepositoryReady: true,
            PendingPaths: pendingPaths,
            CurrentBranch: "master",
            Error: null
        );

    private void SetupStatus(params string[] pendingPaths)
    {
        _git.Setup(service => service.GetStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Status(pendingPaths));
        _git.SetupGet(service => service.HasPendingPush).Returns(false);
    }

    private void SetupSync(
        GitSyncResult result,
        List<IReadOnlyCollection<string>?>? captured = null
    ) =>
        _git.Setup(service =>
                service.SyncAsync(
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<IReadOnlyCollection<string>>()
                )
            )
            .ReturnsAsync(result)
            .Callback<string, bool, CancellationToken, IReadOnlyCollection<string>>(
                (_, _, _, paths) => captured?.Add(paths)
            );

    [Fact]
    public async Task CommitPendingChangesAsync_CommitsOnlyVisiblePaths()
    {
        SetupStatus(
            "Alerts/random_meme/videos/_converted/a.mp4",
            "_trash/deleted.mp4",
            ".staging/tmp.mp4",
            "faces/new.gif"
        );
        var captured = new List<IReadOnlyCollection<string>?>();
        SetupSync(new GitSyncResult(true, true, true, true, null), captured);

        var committed = await Create()
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.True(committed);
        var paths = Assert.Single(captured);
        Assert.Equal(["Alerts/random_meme/videos/_converted/a.mp4", "faces/new.gif"], paths);
    }

    [Fact]
    public async Task CommitPendingChangesAsync_DoesNothing_WhenOnlyServicePathsChanged()
    {
        SetupStatus("_trash/deleted.mp4", ".git/lock", ".staging/tmp.mp4");

        var committed = await Create()
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(committed);
        _git.Verify(
            service =>
                service.SyncAsync(
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<IReadOnlyCollection<string>>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task CommitPendingChangesAsync_DoesNothing_WhenNothingPending()
    {
        SetupStatus();

        var committed = await Create()
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(committed);
        _git.Verify(
            service =>
                service.SyncAsync(
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<IReadOnlyCollection<string>>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task CommitPendingChangesAsync_ReturnsFalse_WhenGitSynchronizationIsDisabled()
    {
        SetupStatus("faces/new.gif");
        SetupSync(GitSyncResult.NotAttempted(isRepositoryReady: true));

        var committed = await Create()
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(committed);
    }

    [Fact]
    public async Task CommitPendingChangesAsync_DoesNotThrow_WhenRepositoryIsNotReady()
    {
        _git.Setup(service => service.GetStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new GitStatusResult(false, [], null, "Каталог не является Git-репозиторием")
            );

        var committed = await Create()
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(committed);
        _git.Verify(
            service =>
                service.SyncAsync(
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<IReadOnlyCollection<string>>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task CommitPendingChangesAsync_DoesNotThrow_WhenPushFails()
    {
        SetupStatus("faces/new.gif");
        SetupSync(GitSyncResult.Failed("push rejected", isRepositoryReady: true));

        var committed = await Create()
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(committed);
    }

    /// <summary>
    /// Первая сверка после старта видит ещё не прогретый кэш: заглушка
    /// «Состояние Git обновляется…» — не ошибка, иначе каждый старт MediaStorage
    /// писал бы ERROR и поднимал алерт Grafana → Telegram.
    /// </summary>
    [Fact]
    public async Task CommitPendingChangesAsync_SkipsSilently_WhileStatusCacheIsLoading()
    {
        _git.Setup(service => service.GetStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GitStatusResult(false, [], null, "Состояние Git обновляется…"));
        _statusCache.SetupGet(cache => cache.IsRefreshing).Returns(true);

        var committed = await Create()
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(committed);
        _git.Verify(
            service =>
                service.SyncAsync(
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<IReadOnlyCollection<string>>()
                ),
            Times.Never
        );
        _logger.Verify(
            logger =>
                logger.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception?>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Never
        );
    }

    /// <summary>
    /// Неудачный push оставляет коммит в локальном HEAD, поэтому status пуст.
    /// Без повторной отправки изменение не доедет до GitHub.
    /// </summary>
    [Fact]
    public async Task CommitPendingChangesAsync_RetriesPush_WhenPreviousPushFailed()
    {
        SetupStatus("faces/new.gif");
        SetupSync(GitSyncResult.Failed("push rejected", isRepositoryReady: true));
        var committer = Create();

        Assert.False(
            await committer.CommitPendingChangesAsync(TestContext.Current.CancellationToken)
        );

        SetupStatus();
        _git.Setup(service => service.PushAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GitSyncResult(true, true, false, true, null));
        _git.SetupGet(service => service.HasPendingPush).Returns(true);

        Assert.False(
            await committer.CommitPendingChangesAsync(TestContext.Current.CancellationToken)
        );

        _git.Verify(service => service.PushAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Сверка идёт раз в минуту: при недоступном remote одинаковая ошибка не
    /// должна писаться в журнал каждую минуту.
    /// </summary>
    [Fact]
    public async Task CommitPendingChangesAsync_LogsRepeatedFailureOnlyOnce()
    {
        SetupStatus("faces/new.gif");
        SetupSync(GitSyncResult.Failed("push rejected", isRepositoryReady: true));
        var committer = Create();

        await committer.CommitPendingChangesAsync(TestContext.Current.CancellationToken);
        await committer.CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        _logger.Verify(
            logger =>
                logger.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception?>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Once
        );
    }
}
